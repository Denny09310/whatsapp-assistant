using System.Globalization;

using Assistant.Api.Options;

using Microsoft.Extensions.Options;

namespace Assistant.Api.Services;

internal sealed class TaskReminderService(
    ITaskReminderStore store,
    IOptions<TaskReminderOptions> options,
    TimeProvider timeProvider)
{
    private const int MaximumTextLength = 300;
    private const int MaximumReminderDelayMinutes = 365 * 24 * 60;
    private const string LocalDateTimeFormat = "yyyy-MM-dd'T'HH:mm";
    private readonly TimeZoneInfo _timeZone =
        TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public async Task<AssistantTaskRecord> AddTaskAsync(
        string chatId,
        string title,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        var normalizedTitle = ValidateText(title, nameof(title));
        var task = new AssistantTaskRecord(
            Guid.NewGuid(),
            normalizedTitle,
            timeProvider.GetUtcNow(),
            CompletedAtUtc: null);

        await store.AddTaskAsync(chatId, task, cancellationToken);
        return task;
    }

    public async Task<IReadOnlyList<AssistantTaskRecord>> ListTasksAsync(
        string chatId,
        bool includeCompleted,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        var tasks = await store.ListTasksAsync(chatId, cancellationToken);

        return tasks
            .Where(task => includeCompleted || task.CompletedAtUtc is null)
            .OrderBy(task => task.CreatedAtUtc)
            .ToArray();
    }

    public Task<bool> CompleteTaskAsync(
        string chatId,
        string taskId,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        if (!Guid.TryParse(taskId, out var parsedId))
        {
            return Task.FromResult(false);
        }

        return store.CompleteTaskAsync(
            chatId,
            parsedId,
            timeProvider.GetUtcNow(),
            cancellationToken);
    }

    public Task<bool> DeleteTaskAsync(
        string chatId,
        string taskId,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        return Guid.TryParse(taskId, out var parsedId)
            ? store.DeleteTaskAsync(chatId, parsedId, cancellationToken)
            : Task.FromResult(false);
    }

    public async Task<AssistantReminderRecord> CreateReminderAsync(
        string chatId,
        string text,
        string localDateTime,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        var normalizedText = ValidateText(text, nameof(text));

        if (!DateTime.TryParseExact(
                localDateTime,
                LocalDateTimeFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsedLocalTime))
        {
            throw new ArgumentException(
                $"Reminder time must use {LocalDateTimeFormat}.",
                nameof(localDateTime));
        }

        var localTime = DateTime.SpecifyKind(parsedLocalTime, DateTimeKind.Unspecified);
        if (_timeZone.IsInvalidTime(localTime))
        {
            throw new ArgumentException(
                $"That local time does not exist in the {_timeZone.Id} time zone because of a clock change.",
                nameof(localDateTime));
        }

        if (_timeZone.IsAmbiguousTime(localTime))
        {
            throw new ArgumentException(
                $"That local time occurs twice in the {_timeZone.Id} time zone because of a clock change. Choose a different time.",
                nameof(localDateTime));
        }

        var dueAtUtc = new DateTimeOffset(
            TimeZoneInfo.ConvertTimeToUtc(localTime, _timeZone),
            TimeSpan.Zero);
        var nowUtc = timeProvider.GetUtcNow();
        if (dueAtUtc <= nowUtc)
        {
            throw new ArgumentException(
                "Reminder time must be in the future.",
                nameof(localDateTime));
        }

        return await StoreReminderAsync(
            chatId,
            normalizedText,
            nowUtc,
            dueAtUtc,
            cancellationToken);
    }

    public async Task<AssistantReminderRecord> CreateReminderInAsync(
        string chatId,
        string text,
        int minutesFromNow,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        var normalizedText = ValidateText(text, nameof(text));
        if (minutesFromNow is < 1 or > MaximumReminderDelayMinutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(minutesFromNow),
                $"Reminder delay must be between 1 and {MaximumReminderDelayMinutes} minutes.");
        }

        var nowUtc = timeProvider.GetUtcNow();
        return await StoreReminderAsync(
            chatId,
            normalizedText,
            nowUtc,
            nowUtc.AddMinutes(minutesFromNow),
            cancellationToken);
    }

    public async Task<IReadOnlyList<AssistantReminderRecord>> ListRemindersAsync(
        string chatId,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        var reminders = await store.ListRemindersAsync(chatId, cancellationToken);
        return reminders
            .OrderBy(reminder => reminder.DueAtUtc)
            .ToArray();
    }

    public Task<bool> CancelReminderAsync(
        string chatId,
        string reminderId,
        CancellationToken cancellationToken)
    {
        ValidateChatId(chatId);
        return Guid.TryParse(reminderId, out var parsedId)
            ? store.CancelReminderAsync(chatId, parsedId, cancellationToken)
            : Task.FromResult(false);
    }

    private async Task<AssistantReminderRecord> StoreReminderAsync(
        string chatId,
        string text,
        DateTimeOffset createdAtUtc,
        DateTimeOffset dueAtUtc,
        CancellationToken cancellationToken)
    {
        var reminder = new AssistantReminderRecord(
            Guid.NewGuid(),
            text,
            createdAtUtc,
            dueAtUtc);
        await store.AddReminderAsync(chatId, reminder, cancellationToken);
        return reminder;
    }

    private static string ValidateText(string value, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);

        var normalizedValue = value.Trim();
        if (normalizedValue.Length > MaximumTextLength)
        {
            throw new ArgumentException(
                $"Text must be {MaximumTextLength} characters or fewer.",
                parameterName);
        }

        return normalizedValue;
    }

    private static void ValidateChatId(string chatId)
        => ArgumentException.ThrowIfNullOrWhiteSpace(chatId);
}
