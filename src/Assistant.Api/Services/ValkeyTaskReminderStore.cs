using System.Text.Json;

using StackExchange.Redis;

namespace Assistant.Api.Services;

/// <summary>Persists tasks and reminders in Valkey/Redis.</summary>
internal sealed class ValkeyTaskReminderStore(IConnectionMultiplexer connection) : ITaskReminderStore
{
    private const string KeyPrefix = "whatsapp-assistant:tasks-reminders:";
    private const string DueKey = KeyPrefix + "reminders:due";
    private const string LeasedKey = KeyPrefix + "reminders:leased";
    private const string ReminderHashPrefix = KeyPrefix + "reminders:chat:";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private const string AddReminderScript = """
        redis.call('HSET', KEYS[1], ARGV[1], ARGV[2])
        return redis.call('ZADD', KEYS[2], ARGV[3], ARGV[4])
        """;

    private const string ClaimScript = """
        local members = redis.call('ZRANGEBYSCORE', KEYS[1], '-inf', ARGV[1], 'LIMIT', 0, 1)
        if #members == 0 then return nil end
        local member = members[1]
        redis.call('ZREM', KEYS[1], member)
        local separator = string.find(member, '|', 1, true)
        local chatToken = string.sub(member, 1, separator - 1)
        local reminderId = string.sub(member, separator + 1)
        local hashKey = ARGV[3] .. chatToken
        local payload = redis.call('HGET', hashKey, reminderId)
        if not payload then return nil end
        local leaseExpiry = tonumber(ARGV[1]) + tonumber(ARGV[2])
        redis.call('ZADD', KEYS[2], leaseExpiry, member)
        return {member, payload, tostring(leaseExpiry)}
        """;

    private const string RequeueExpiredScript = """
        local members = redis.call('ZRANGEBYSCORE', KEYS[1], '-inf', ARGV[1])
        local count = 0
        for _, member in ipairs(members) do
            redis.call('ZREM', KEYS[1], member)
            local separator = string.find(member, '|', 1, true)
            local chatToken = string.sub(member, 1, separator - 1)
            local reminderId = string.sub(member, separator + 1)
            local hashKey = ARGV[2] .. chatToken
            if redis.call('HEXISTS', hashKey, reminderId) == 1 then
                redis.call('ZADD', KEYS[2], ARGV[1], member)
                count = count + 1
            end
        end
        return count
        """;

    private const string CompleteDeliveryScript = """
        local member = ARGV[1] .. '|' .. ARGV[2]
        redis.call('ZREM', KEYS[1], member)
        redis.call('ZREM', KEYS[2], member)
        return redis.call('HDEL', KEYS[3], ARGV[2])
        """;

    private const string RetryDeliveryScript = """
        local member = ARGV[1] .. '|' .. ARGV[2]
        redis.call('ZREM', KEYS[2], member)
        if redis.call('HEXISTS', KEYS[3], ARGV[2]) == 1 then
            return redis.call('ZADD', KEYS[1], ARGV[3], member)
        end
        return 0
        """;

    public async Task AddTaskAsync(
        string chatId,
        AssistantTaskRecord task,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Database.HashSetAsync(
            TaskHashKey(chatId),
            task.Id.ToString("N"),
            Serialize(task));
    }

    public async Task<IReadOnlyList<AssistantTaskRecord>> ListTasksAsync(
        string chatId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await Database.HashGetAllAsync(TaskHashKey(chatId));
        return entries
            .Select(entry => Deserialize<AssistantTaskRecord>(entry.Value))
            .Where(task => task is not null)
            .Cast<AssistantTaskRecord>()
            .ToArray();
    }

    public async Task<bool> CompleteTaskAsync(
        string chatId,
        Guid taskId,
        DateTimeOffset completedAtUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = TaskHashKey(chatId);
        var field = taskId.ToString("N");
        var value = await Database.HashGetAsync(key, field);
        var task = Deserialize<AssistantTaskRecord>(value);
        if (task is null)
        {
            return false;
        }

        await Database.HashSetAsync(
            key,
            field,
            Serialize(task with { CompletedAtUtc = completedAtUtc }));
        return true;
    }

    public async Task<bool> DeleteTaskAsync(
        string chatId,
        Guid taskId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await Database.HashDeleteAsync(TaskHashKey(chatId), taskId.ToString("N"));
    }

    public async Task AddReminderAsync(
        string chatId,
        AssistantReminderRecord reminder,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var chatToken = ChatToken(chatId);
        var reminderId = reminder.Id.ToString("N");
        var member = ReminderMember(chatToken, reminderId);
        await Database.ScriptEvaluateAsync(
            AddReminderScript,
            [ReminderHashKey(chatToken), DueKey],
            [
                reminderId,
                Serialize(reminder),
                reminder.DueAtUtc.ToUnixTimeMilliseconds(),
                member
            ]);
    }

    public async Task<IReadOnlyList<AssistantReminderRecord>> ListRemindersAsync(
        string chatId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var entries = await Database.HashGetAllAsync(ReminderHashKey(ChatToken(chatId)));
        return entries
            .Select(entry => Deserialize<AssistantReminderRecord>(entry.Value))
            .Where(reminder => reminder is not null)
            .Cast<AssistantReminderRecord>()
            .ToArray();
    }

    public async Task<bool> CancelReminderAsync(
        string chatId,
        Guid reminderId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = ChatToken(chatId);
        var id = reminderId.ToString("N");
        var result = await Database.ScriptEvaluateAsync(
            CompleteDeliveryScript,
            [DueKey, LeasedKey, ReminderHashKey(token)],
            [token, id]);
        return (long)result > 0;
    }

    public async Task RequeueExpiredReminderLeasesAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Database.ScriptEvaluateAsync(
            RequeueExpiredScript,
            [LeasedKey, DueKey],
            [nowUtc.ToUnixTimeMilliseconds(), ReminderHashPrefix]);
    }

    public async Task<ReminderDeliveryLease?> ClaimNextDueReminderAsync(
        DateTimeOffset nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (leaseDuration <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(leaseDuration));
        }

        var claimResult = await Database.ScriptEvaluateAsync(
            ClaimScript,
            [DueKey, LeasedKey],
            [
                nowUtc.ToUnixTimeMilliseconds(),
                (long)leaseDuration.TotalMilliseconds,
                ReminderHashPrefix
            ]);
        if (claimResult.IsNull)
        {
            return null;
        }

        var result = (RedisResult[]?)claimResult;
        if (result is not { Length: 3 })
        {
            return null;
        }

        var member = (string?)result[0];
        var payload = (string?)result[1];
        var leaseExpiry = (string?)result[2];
        var reminder = Deserialize<AssistantReminderRecord>(payload);
        if (member is null
            || reminder is null
            || !long.TryParse(leaseExpiry, out var leaseExpiryMilliseconds))
        {
            return null;
        }

        var separator = member.IndexOf('|');
        if (separator <= 0)
        {
            return null;
        }

        var chatId = ChatIdFromToken(member[..separator]);
        return new ReminderDeliveryLease(
            chatId,
            reminder,
            DateTimeOffset.FromUnixTimeMilliseconds(leaseExpiryMilliseconds));
    }

    public async Task CompleteReminderDeliveryAsync(
        string chatId,
        Guid reminderId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = ChatToken(chatId);
        await Database.ScriptEvaluateAsync(
            CompleteDeliveryScript,
            [DueKey, LeasedKey, ReminderHashKey(token)],
            [token, reminderId.ToString("N")]);
    }

    public async Task RetryReminderDeliveryAsync(
        string chatId,
        Guid reminderId,
        DateTimeOffset retryAtUtc,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var token = ChatToken(chatId);
        await Database.ScriptEvaluateAsync(
            RetryDeliveryScript,
            [DueKey, LeasedKey, ReminderHashKey(token)],
            [token, reminderId.ToString("N"), retryAtUtc.ToUnixTimeMilliseconds()]);
    }

    private IDatabase Database => connection.GetDatabase();

    private static RedisKey TaskHashKey(string chatId)
        => KeyPrefix + "tasks:chat:" + ChatToken(chatId);

    private static RedisKey ReminderHashKey(string chatToken)
        => ReminderHashPrefix + chatToken;

    private static string ChatToken(string chatId)
        => Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(chatId))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static string ChatIdFromToken(string token)
    {
        var base64 = token.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + ((4 - base64.Length % 4) % 4), '=');
        return System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }

    private static string ReminderMember(string chatToken, string reminderId)
        => $"{chatToken}|{reminderId}";

    private static RedisValue Serialize<T>(T value)
        => JsonSerializer.Serialize(value, JsonOptions);

    private static T? Deserialize<T>(RedisValue value)
        => value.IsNullOrEmpty ? default : JsonSerializer.Deserialize<T>((string)value!, JsonOptions);

    private static T? Deserialize<T>(string? value)
        => string.IsNullOrEmpty(value) ? default : JsonSerializer.Deserialize<T>(value, JsonOptions);
}
