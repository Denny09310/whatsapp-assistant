using System.Text.Json.Serialization;

using Assistant.Api.Options;

using Microsoft.Extensions.Options;

namespace Assistant.Api.Services;

/// <summary>Client for sending messages through the WAHA HTTP API.</summary>
public sealed class WahaClient(
    HttpClient httpClient,
    IOptions<WahaOptions> options)
{
    private readonly string _session = options.Value.Session;

    /// <summary>Sends a text message to a WhatsApp chat.</summary>
    /// <param name="chatId">The WAHA chat identifier, such as a contact or group chat ID.</param>
    /// <param name="text">The message text.</param>
    /// <param name="replyTo">Optional WAHA message ID to reply to.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task SendTextAsync(
        string chatId,
        string text,
        string? replyTo = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chatId);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        using var response = await httpClient.PostAsJsonAsync(
            "sendText",
            new SendTextRequest(_session, chatId, text, replyTo),
            cancellationToken);

        response.EnsureSuccessStatusCode();
    }

    /// <summary>Shows the typing indicator in a WhatsApp chat.</summary>
    /// <param name="chatId">The WAHA chat identifier.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task StartTypingAsync(
        string chatId,
        CancellationToken cancellationToken = default)
        => SetPresenceAsync(chatId, "typing", cancellationToken);

    /// <summary>Clears the typing indicator in a WhatsApp chat.</summary>
    /// <param name="chatId">The WAHA chat identifier.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task StopTypingAsync(
        string chatId,
        CancellationToken cancellationToken = default)
        => SetPresenceAsync(chatId, "paused", cancellationToken);

    /// <summary>Gets the configured WAHA session status.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    public async Task<string?> GetSessionStatusAsync(
        CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.GetAsync(
            $"sessions/{Uri.EscapeDataString(_session)}",
            cancellationToken);

        response.EnsureSuccessStatusCode();

        var session = await response.Content.ReadFromJsonAsync<SessionResponse>(
            cancellationToken: cancellationToken);
        return session?.Status;
    }

    private async Task SetPresenceAsync(
        string chatId,
        string presence,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chatId);

        using var response = await httpClient.PostAsJsonAsync(
            $"{Uri.EscapeDataString(_session)}/presence",
            new PresenceRequest(chatId, presence),
            cancellationToken);

        response.EnsureSuccessStatusCode();
    }

    private sealed record SendTextRequest(
        [property: JsonPropertyName("session")] string Session,
        [property: JsonPropertyName("chatId")] string ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("reply_to")]
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        string? ReplyTo);

    private sealed record PresenceRequest(
        [property: JsonPropertyName("chatId")] string ChatId,
        [property: JsonPropertyName("presence")] string Presence);

    private sealed record SessionResponse(
        [property: JsonPropertyName("status")] string? Status);
}