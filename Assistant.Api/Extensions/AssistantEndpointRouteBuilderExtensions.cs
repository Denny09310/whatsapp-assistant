using Assistant.Api.Contracts;
using Assistant.Api.Services;
using Scalar.AspNetCore;

namespace Assistant.Api.Extensions;

internal static class AssistantEndpointRouteBuilderExtensions
{
    internal static WebApplication MapAssistantEndpoints(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapOpenApi();
            app.MapScalarApiReference();
        }

        app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
        app.MapWahaWebhookEndpoints();

        app.MapPost("/chat", async (
            ChatRequest request,
            AssistantChatService assistant,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Message))
            {
                return Results.BadRequest(new { error = "Message is required." });
            }

            var reply = await assistant.GetReplyAsync(request.Message, cancellationToken);
            return Results.Ok(new ChatResponse(reply));
        });

        app.MapMcp("/mcp");

        return app;
    }
}
