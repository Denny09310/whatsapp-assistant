using Microsoft.Extensions.Caching.Memory;

namespace Assistant.Api.Services;

/// <summary>Stores a short-lived, bounded conversation history per WhatsApp chat.</summary>
internal sealed class ConversationContextStore(IMemoryCache memoryCache)
{
    private const int MaximumTurnsPerChat = 4;
    private static readonly TimeSpan InactivityExpiration = TimeSpan.FromHours(1);
    private const string CacheKeyPrefix = "conversation-context:";
    private readonly object _stateCreationLock = new();

    public async ValueTask<ConversationLease> BeginTurnAsync(
        string chatId,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chatId);

        var cacheKey = $"{CacheKeyPrefix}{chatId}";
        ConversationState state;
        lock (_stateCreationLock)
        {
            if (!memoryCache.TryGetValue(cacheKey, out ConversationState? cachedState))
            {
                cachedState = new ConversationState();
                memoryCache.Set(
                    cacheKey,
                    cachedState,
                    new MemoryCacheEntryOptions
                    {
                        SlidingExpiration = InactivityExpiration
                    });
            }

            state = cachedState!;
        }

        await state.Gate.WaitAsync(cancellationToken);

        // Refresh the inactivity expiration after waiting for any in-flight turn.
        memoryCache.Set(
            cacheKey,
            state,
            new MemoryCacheEntryOptions
            {
                SlidingExpiration = InactivityExpiration
            });

        return new ConversationLease(state, MaximumTurnsPerChat);
    }

    internal sealed record ConversationTurn(string UserMessage, string AssistantReply);

    internal sealed class ConversationState
    {
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public List<ConversationTurn> Turns { get; } = [];
    }

    internal sealed class ConversationLease(
        ConversationState state,
        int maximumTurns) : IAsyncDisposable
    {
        private ConversationState? _state = state;

        public IReadOnlyList<ConversationTurn> GetRecentTurns()
        {
            var currentState = GetState();
            var firstTurn = Math.Max(0, currentState.Turns.Count - maximumTurns);
            return currentState.Turns.Skip(firstTurn).ToArray();
        }

        public void CompleteTurn(string userMessage, string assistantReply)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(userMessage);
            ArgumentException.ThrowIfNullOrWhiteSpace(assistantReply);

            var currentState = GetState();
            currentState.Turns.Add(new ConversationTurn(userMessage, assistantReply));
            if (currentState.Turns.Count > maximumTurns)
            {
                currentState.Turns.RemoveRange(
                    0,
                    currentState.Turns.Count - maximumTurns);
            }
        }

        public ValueTask DisposeAsync()
        {
            Interlocked.Exchange(ref _state, null)?.Gate.Release();
            return ValueTask.CompletedTask;
        }

        private ConversationState GetState()
            => _state ?? throw new ObjectDisposedException(nameof(ConversationLease));
    }
}
