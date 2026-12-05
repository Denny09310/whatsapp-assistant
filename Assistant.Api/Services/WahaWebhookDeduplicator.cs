using Microsoft.Extensions.Caching.Memory;

namespace Assistant.Api.Services;

/// <summary>Prevents WAHA retries from producing duplicate assistant replies.</summary>
internal sealed class WahaWebhookDeduplicator(IMemoryCache memoryCache)
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);
    private readonly object _sync = new();
    private readonly HashSet<string> _inFlight = [];

    public bool TryBegin(string messageId)
    {
        lock (_sync)
        {
            return !memoryCache.TryGetValue(messageId, out _) && _inFlight.Add(messageId);
        }
    }

    public void MarkCompleted(string messageId)
    {
        lock (_sync)
        {
            _inFlight.Remove(messageId);
            memoryCache.Set(messageId, true, Retention);
        }
    }

    public void Release(string messageId)
    {
        lock (_sync)
        {
            _inFlight.Remove(messageId);
        }
    }
}
