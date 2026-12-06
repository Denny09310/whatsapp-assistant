using System.ClientModel;

using Assistant.Api.Extensions;
using Assistant.Api.HealthChecks;
using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

using ModelContextProtocol.AspNetCore;

using OpenAI;

using StackExchange.Redis;

using OpenAIChatClient = OpenAI.Chat.ChatClient;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
builder.Services.AddAssistantOptions(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddCheck<WahaSessionHealthCheck>("waha-session", tags: ["ready"]);

builder.Services.AddSingleton<IChatClient>(services =>
{
    var options = services.GetRequiredService<IOptions<LlmOptions>>().Value;
    var chatClient = new OpenAIChatClient(
        options.Model,
        new ApiKeyCredential(options.ApiKey),
        new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) });

    return new FunctionInvokingChatClient(chatClient.AsIChatClient())
    {
        MaximumIterationsPerRequest = options.MaxToolIterations
    };
});
builder.Services.AddSingleton<AssistantChatService>();
builder.Services.AddSingleton<ConversationContextStore>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<WahaWebhookDeduplicator>();
builder.Services.AddSingleton<IConnectionMultiplexer>(services =>
{
    var options = services.GetRequiredService<IOptions<TaskReminderOptions>>().Value;
    return ConnectionMultiplexer.Connect(options.RedisConnectionString);
});
builder.Services.AddSingleton<ITaskReminderStore, ValkeyTaskReminderStore>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TaskReminderService>();
builder.Services.AddHostedService<ReminderDeliveryWorker>();

builder.Services.AddHttpClient<SearxngSearchService>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<WebResearchOptions>>().Value;
    client.BaseAddress = new Uri($"{options.SearxngBaseUrl.TrimEnd('/')}/");
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
});

builder.Services.AddHttpClient<PageInspectionService>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<WebResearchOptions>>().Value;
    client.Timeout = TimeSpan.FromSeconds(options.RequestTimeoutSeconds);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    AllowAutoRedirect = false,
    UseProxy = false,
    ConnectCallback = PageInspectionService.ConnectToPublicAddressAsync
});

builder.Services.AddHttpClient<WahaClient>((services, client) =>
{
    var options = services.GetRequiredService<IOptions<WahaOptions>>().Value;
    client.BaseAddress = new Uri($"{options.BaseUrl.TrimEnd('/')}/api/");

    if (!string.IsNullOrWhiteSpace(options.ApiKey))
    {
        client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", options.ApiKey);
    }
});

builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
        options.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();
app.MapAssistantEndpoints();

app.Run();
