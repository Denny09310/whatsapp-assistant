using System.Security.Cryptography;
using System.Text;

using Assistant.Api.Contracts;
using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.Options;

namespace Assistant.Api.Extensions;

internal static class WahaWebhookEndpointRouteBuilderExtensions
{
    private const string SecretHeaderName = "X-Webhook-Secret";

    internal static WebApplication MapWahaWebhookEndpoints(this WebApplication app)
    {
        app.MapPost("/webhooks/waha", async (
            WahaWebhookRequest webhook,
            HttpRequest request,
            IOptions<WahaOptions> options,
            WahaWebhookDeduplicator deduplicator,
            AssistantChatService assistant,
            WahaClient wahaClient,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("Assistant.Api.WahaWebhook");
            var webhookSecret = options.Value.WebhookSecret;
            if (string.IsNullOrWhiteSpace(webhookSecret))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "WAHA webhook secret is not configured.");
            }

            if (!HasValidSecret(request, webhookSecret))
            {
                return Results.Unauthorized();
            }

            if (!string.Equals(webhook.Event, "message", StringComparison.Ordinal)
                || !string.Equals(
                    webhook.Session,
                    options.Value.Session,
                    StringComparison.Ordinal)
                || webhook.Payload is not
                {
                    FromMe: false,
                    Id.Length: > 0,
                    From.Length: > 0,
                    Body.Length: > 0

                } message
                || string.IsNullOrWhiteSpace(message.Body))
            {
                return Results.Ok(new { status = "ignored" });
            }

            var deduplicationKey = $"{webhook.Session}:{message.Id}";
            if (!deduplicator.TryBegin(deduplicationKey))
            {
                return Results.Ok(new { status = "duplicate" });
            }

            try
            {
                try
                {
                    await wahaClient.StartTypingAsync(message.From, cancellationToken);
                }
                catch (Exception exception) when (
                    exception is not OperationCanceledException
                    || !cancellationToken.IsCancellationRequested)
                {
                    logger.LogWarning(
                        exception,
                        "Could not start WAHA typing presence for chat {ChatId}.",
                        message.From);
                }

                var reply = await assistant.GetReplyAsync(
                    message.From,
                    message.Body,
                    cancellationToken);

                if (string.IsNullOrWhiteSpace(reply))
                {
                    deduplicator.Release(deduplicationKey);
                    return Results.StatusCode(StatusCodes.Status502BadGateway);
                }

                await wahaClient.SendTextAsync(
                    message.From,
                    reply,
                    message.Id,
                    cancellationToken);

                deduplicator.MarkCompleted(deduplicationKey);
                return Results.Ok(new { status = "processed" });
            }
            catch
            {
                deduplicator.Release(deduplicationKey);
                throw;
            }
            finally
            {
                using var stopTypingTimeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(5));
                try
                {
                    await wahaClient.StopTypingAsync(
                        message.From,
                        stopTypingTimeout.Token);
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        exception,
                        "Could not clear WAHA typing presence for chat {ChatId}.",
                        message.From);
                }
            }
        })
        .WithName("ReceiveWahaWebhook")
        .WithSummary("Receive WAHA message events")
        .WithDescription(
            "Accepts authenticated WAHA message events, forwards inbound text to the assistant, and sends the reply to WhatsApp.")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status503ServiceUnavailable)
        .Produces(StatusCodes.Status502BadGateway);

        return app;
    }

    private static bool HasValidSecret(HttpRequest request, string expectedSecret)
    {
        if (!request.Headers.TryGetValue(SecretHeaderName, out var suppliedValues)
            || suppliedValues.Count != 1
            || string.IsNullOrEmpty(suppliedValues[0]))
        {
            return false;
        }

        var supplied = Encoding.UTF8.GetBytes(suppliedValues[0]!);
        var expected = Encoding.UTF8.GetBytes(expectedSecret);
        return supplied.Length == expected.Length
            && CryptographicOperations.FixedTimeEquals(supplied, expected);
    }
}
