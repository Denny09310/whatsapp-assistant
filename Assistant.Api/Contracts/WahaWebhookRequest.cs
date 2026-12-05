using System.Text.Json.Serialization;

namespace Assistant.Api.Contracts;

/// <summary>A WAHA webhook event envelope.</summary>
public sealed record WahaWebhookRequest(
    [property: JsonPropertyName("event")] string? Event,
    [property: JsonPropertyName("session")] string? Session,
    [property: JsonPropertyName("payload")] WahaWebhookMessage? Payload);

/// <summary>The message fields used to process an incoming WAHA message event.</summary>
public sealed record WahaWebhookMessage(
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("from")] string? From,
    [property: JsonPropertyName("fromMe")] bool? FromMe,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("hasMedia")] bool? HasMedia);
