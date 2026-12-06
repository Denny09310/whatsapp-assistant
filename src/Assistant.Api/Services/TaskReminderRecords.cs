namespace Assistant.Api.Services;

internal sealed record AssistantTaskRecord(
    Guid Id,
    string Title,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? CompletedAtUtc);

internal sealed record AssistantReminderRecord(
    Guid Id,
    string Text,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset DueAtUtc);

internal sealed record ReminderDeliveryLease(
    string ChatId,
    AssistantReminderRecord Reminder,
    DateTimeOffset LeaseExpiresAtUtc);

internal interface ITaskReminderStore
{
    Task AddTaskAsync(
        string chatId,
        AssistantTaskRecord task,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantTaskRecord>> ListTasksAsync(
        string chatId,
        CancellationToken cancellationToken);

    Task<bool> CompleteTaskAsync(
        string chatId,
        Guid taskId,
        DateTimeOffset completedAtUtc,
        CancellationToken cancellationToken);

    Task<bool> DeleteTaskAsync(
        string chatId,
        Guid taskId,
        CancellationToken cancellationToken);

    Task AddReminderAsync(
        string chatId,
        AssistantReminderRecord reminder,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AssistantReminderRecord>> ListRemindersAsync(
        string chatId,
        CancellationToken cancellationToken);

    Task<bool> CancelReminderAsync(
        string chatId,
        Guid reminderId,
        CancellationToken cancellationToken);

    Task RequeueExpiredReminderLeasesAsync(
        DateTimeOffset nowUtc,
        CancellationToken cancellationToken);

    Task<ReminderDeliveryLease?> ClaimNextDueReminderAsync(
        DateTimeOffset nowUtc,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken);

    Task CompleteReminderDeliveryAsync(
        string chatId,
        Guid reminderId,
        CancellationToken cancellationToken);

    Task RetryReminderDeliveryAsync(
        string chatId,
        Guid reminderId,
        DateTimeOffset retryAtUtc,
        CancellationToken cancellationToken);
}
