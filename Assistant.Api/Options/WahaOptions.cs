using System.ComponentModel.DataAnnotations;

namespace Assistant.Api.Options;

/// <summary>Configuration for the WAHA WhatsApp HTTP API.</summary>
public sealed class WahaOptions
{
    /// <summary>The configuration section containing these settings.</summary>
    public const string SectionName = "Waha";

    /// <summary>The WAHA server's base URL, without the API path.</summary>
    [Required]
    public string BaseUrl { get; set; } = "http://waha:3000";

    /// <summary>The WAHA API key, when API key authentication is enabled.</summary>
    public string? ApiKey { get; set; }

    /// <summary>The shared secret expected in the X-Webhook-Secret header.</summary>
    public string? WebhookSecret { get; set; }

    /// <summary>The WAHA session used for outgoing messages.</summary>
    [Required]
    public string Session { get; set; } = "default";
}
