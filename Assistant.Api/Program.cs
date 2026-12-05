using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using ModelContextProtocol.Client;
using ModelContextProtocol.Server;
using OpenAI;
using System.ClientModel;
using ModelContextProtocol.AspNetCore;
using OpenAIChatClient = OpenAI.Chat.ChatClient;

var builder = WebApplication.CreateBuilder(args);

var llmEndpoint = builder.Configuration["Llm:Endpoint"]
    ?? "http://llama.cpp:8080/v1";
var llmModel = builder.Configuration["Llm:Model"]
    ?? "LFM3-OMNI";
var llmApiKey = builder.Configuration["Llm:ApiKey"]
    ?? "not-required";

builder.Services.AddSingleton<IChatClient>(_ =>
{
    var chatClient = new OpenAIChatClient(
        llmModel,
        new ApiKeyCredential(llmApiKey),
        new OpenAIClientOptions { Endpoint = new Uri(llmEndpoint) });

    return new FunctionInvokingChatClient(chatClient.AsIChatClient());
});

builder.Services.AddMcpServer()
    .WithHttpTransport(options =>
        options.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/chat", async (
    ChatRequest request,
    IChatClient chatClient,
    IConfiguration configuration,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Message))
    {
        return Results.BadRequest(new { error = "Message is required." });
    }

    var mcpEndpoint = configuration["Mcp:Endpoint"]
        ?? "http://localhost:8080/mcp";
    await using var mcpClient = await McpClient.CreateAsync(
        new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(mcpEndpoint),
            TransportMode = HttpTransportMode.StreamableHttp
        }),
        cancellationToken: cancellationToken);

    var tools = await mcpClient.ListToolsAsync(cancellationToken: cancellationToken);
    var messages = new List<ChatMessage>
    {
        new(ChatRole.System, """
            You are a helpful private family assistant. Answer clearly and concisely.
            Use available tools when they are relevant. The current-date tool reports UTC.
            """),
        new(ChatRole.User, request.Message)
    };

    var response = await chatClient.GetResponseAsync(
        messages,
        new ChatOptions { Tools = [.. tools] },
        cancellationToken);

    return Results.Ok(new ChatResponse(response.Text ?? string.Empty));
});

app.MapMcp("/mcp");

app.Run();

public sealed record ChatRequest(string Message);

public sealed record ChatResponse(string Reply);

[McpServerToolType]
public static class DateTools
{
    [McpServerTool, Description("Gets the current date and time in UTC in ISO 8601 format.")]
    public static string GetCurrentDate()
        => DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
}
