using Assistant.Api.Extensions;
using Assistant.Api.Options;
using Assistant.Api.Services;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore;
using OpenAI;
using System.ClientModel;
using OpenAIChatClient = OpenAI.Chat.ChatClient;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();

builder.Services.AddOptions<LlmOptions>()
    .Bind(builder.Configuration.GetSection(LlmOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint)
            && (endpoint.Scheme == Uri.UriSchemeHttp || endpoint.Scheme == Uri.UriSchemeHttps),
        "Llm:Endpoint must be an absolute HTTP or HTTPS URL.")
    .ValidateOnStart();

builder.Services.AddOptions<McpOptions>()
    .Bind(builder.Configuration.GetSection(McpOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.Endpoint, UriKind.Absolute, out var endpoint)
            && (endpoint.Scheme == Uri.UriSchemeHttp || endpoint.Scheme == Uri.UriSchemeHttps),
        "Mcp:Endpoint must be an absolute HTTP or HTTPS URL.")
    .ValidateOnStart();

builder.Services.AddOptions<WebResearchOptions>()
    .Bind(builder.Configuration.GetSection(WebResearchOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.SearxngBaseUrl, UriKind.Absolute, out var endpoint)
            && (endpoint.Scheme == Uri.UriSchemeHttp || endpoint.Scheme == Uri.UriSchemeHttps)
            && string.IsNullOrWhiteSpace(endpoint.UserInfo),
        "WebResearch:SearxngBaseUrl must be an absolute HTTP or HTTPS URL without user information.")
    .ValidateOnStart();

builder.Services.AddOptions<WahaOptions>()
    .Bind(builder.Configuration.GetSection(WahaOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var endpoint)
            && (endpoint.Scheme == Uri.UriSchemeHttp || endpoint.Scheme == Uri.UriSchemeHttps)
            && string.IsNullOrWhiteSpace(endpoint.UserInfo)
            && string.IsNullOrWhiteSpace(endpoint.Query)
            && string.IsNullOrWhiteSpace(endpoint.Fragment),
        "Waha:BaseUrl must be an absolute HTTP or HTTPS URL without user information, query, or fragment.")
    .Validate(
        options => options.ApiKey is null || !options.ApiKey.Any(char.IsControl),
        "Waha:ApiKey cannot contain control characters.")
    .ValidateOnStart();

builder.Services.AddSingleton<IChatClient>(services =>
{
    var options = services.GetRequiredService<IOptions<LlmOptions>>().Value;
    var chatClient = new OpenAIChatClient(
        options.Model,
        new ApiKeyCredential(options.ApiKey),
        new OpenAIClientOptions { Endpoint = new Uri(options.Endpoint) });

    return new FunctionInvokingChatClient(chatClient.AsIChatClient());
});
builder.Services.AddSingleton<AssistantChatService>();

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
