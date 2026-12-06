using Assistant.Api.Options;
using Assistant.Api.Services;

namespace Assistant.Api.Tests;

[TestClass]
public sealed class TaskReminderServiceTests
{
    private static readonly DateTimeOffset CurrentTime =
        new(2030, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task AddTask_ValidTitle_TrimsAndStoresForChat()
    {
        var store = new InMemoryTaskReminderStore();
        var service = CreateService(store);

        var task = await service.AddTaskAsync("chat-one", "  buy milk  ", default);
        var chatTasks = await service.ListTasksAsync("chat-one", includeCompleted: true, default);
        var otherChatTasks = await service.ListTasksAsync("chat-two", includeCompleted: true, default);

        Assert.AreEqual("buy milk", task.Title);
        Assert.AreEqual(1, chatTasks.Count);
        Assert.AreEqual(task.Id, chatTasks[0].Id);
        Assert.AreEqual(0, otherChatTasks.Count);
    }

    [TestMethod]
    public async Task AddTask_EmptyOrTooLongTitle_ThrowsArgumentException()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.AddTaskAsync("chat-one", "  ", default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.AddTaskAsync("chat-one", new string('x', 301), default));

        var acceptedBoundary = await service.AddTaskAsync(
            "chat-one",
            new string('x', 300),
            default);
        Assert.AreEqual(300, acceptedBoundary.Title.Length);
    }

    [TestMethod]
    public async Task ListTasks_ExcludesCompletedUnlessRequested()
    {
        var store = new InMemoryTaskReminderStore();
        var service = CreateService(store);
        var active = await service.AddTaskAsync("chat-one", "active", default);
        var completed = await service.AddTaskAsync("chat-one", "completed", default);
        await service.CompleteTaskAsync("chat-one", completed.Id.ToString("N"), default);

        var activeTasks = await service.ListTasksAsync(
            "chat-one",
            includeCompleted: false,
            default);
        var allTasks = await service.ListTasksAsync(
            "chat-one",
            includeCompleted: true,
            default);

        Assert.AreEqual(1, activeTasks.Count);
        Assert.AreEqual(active.Id, activeTasks[0].Id);
        Assert.AreEqual(2, allTasks.Count);
    }

    [TestMethod]
    public async Task CompleteTask_ExistingTask_RecordsCompletionTime()
    {
        var store = new InMemoryTaskReminderStore();
        var service = CreateService(store);
        var task = await service.AddTaskAsync("chat-one", "finish report", default);

        var completed = await service.CompleteTaskAsync(
            "chat-one",
            task.Id.ToString("N"),
            default);
        var taskFromOtherChat = await service.CompleteTaskAsync(
            "chat-two",
            task.Id.ToString("N"),
            default);
        var storedTask = (await service.ListTasksAsync(
            "chat-one",
            includeCompleted: true,
            default))[0];

        Assert.IsTrue(completed);
        Assert.IsFalse(taskFromOtherChat);
        Assert.AreEqual(CurrentTime, storedTask.CompletedAtUtc);
    }

    [TestMethod]
    public async Task DeleteTask_MalformedOrUnknownId_ReturnsFalse()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        Assert.IsFalse(await service.DeleteTaskAsync("chat-one", "not-an-id", default));
        Assert.IsFalse(await service.DeleteTaskAsync(
            "chat-one",
            Guid.NewGuid().ToString("N"),
            default));
    }

    [TestMethod]
    public async Task CreateReminder_UtcLocalTime_StoresFutureUtcInstant()
    {
        var store = new InMemoryTaskReminderStore();
        var service = CreateService(store);

        var reminder = await service.CreateReminderAsync(
            "chat-one",
            "take medicine",
            "2030-01-01T11:30",
            default);

        Assert.AreEqual(new DateTimeOffset(2030, 1, 1, 11, 30, 0, TimeSpan.Zero), reminder.DueAtUtc);
        Assert.AreEqual(reminder.Id, (await service.ListRemindersAsync("chat-one", default))[0].Id);
        Assert.AreEqual(0, (await service.ListRemindersAsync("chat-two", default)).Count);
    }

    [TestMethod]
    public async Task CreateReminderIn_OneMinute_SchedulesOneMinuteFromCurrentTime()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        var reminder = await service.CreateReminderInAsync(
            "chat-one",
            "drink water",
            1,
            default);

        Assert.AreEqual(CurrentTime.AddMinutes(1), reminder.DueAtUtc);
    }

    [TestMethod]
    public async Task CreateReminderIn_FiveMinutes_SchedulesFiveMinutesFromCurrentTime()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        var reminder = await service.CreateReminderInAsync(
            "chat-one",
            "drink water",
            5,
            default);

        Assert.AreEqual(CurrentTime.AddMinutes(5), reminder.DueAtUtc);
    }

    [TestMethod]
    public async Task CreateReminderIn_NonpositiveDelay_ThrowsArgumentOutOfRangeException()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => service.CreateReminderInAsync("chat-one", "drink water", 0, default));
        await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
            () => service.CreateReminderInAsync("chat-one", "drink water", -1, default));
    }

    [TestMethod]
    public async Task CreateReminder_ConfiguredTimeZone_ConvertsLocalTimeToUtc()
    {
        var service = CreateService(
            new InMemoryTaskReminderStore(),
            "Europe/Rome");

        var reminder = await service.CreateReminderAsync(
            "chat-one",
            "call home",
            "2030-01-01T12:00",
            default);

        Assert.AreEqual(new DateTimeOffset(2030, 1, 1, 11, 0, 0, TimeSpan.Zero), reminder.DueAtUtc);
    }

    [TestMethod]
    public async Task CreateReminder_MalformedOrPastTime_ThrowsArgumentException()
    {
        var service = CreateService(new InMemoryTaskReminderStore());

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateReminderAsync("chat-one", "call home", "tomorrow", default));
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateReminderAsync("chat-one", "call home", "2030-01-01T10:00", default));
    }

    [TestMethod]
    public async Task CreateReminder_InvalidDaylightSavingTime_RejectsNonexistentLocalTime()
    {
        var service = CreateService(
            new InMemoryTaskReminderStore(),
            "Europe/Rome",
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateReminderAsync("chat-one", "call home", "2025-03-30T02:30", default));
    }

    [TestMethod]
    public async Task CreateReminder_AmbiguousDaylightSavingTime_RejectsRepeatedLocalTime()
    {
        var service = CreateService(
            new InMemoryTaskReminderStore(),
            "Europe/Rome",
            new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => service.CreateReminderAsync("chat-one", "call home", "2025-10-26T02:30", default));
    }

    [TestMethod]
    public async Task CancelReminder_OnlyCancelsReminderInCurrentChat()
    {
        var service = CreateService(new InMemoryTaskReminderStore());
        var reminder = await service.CreateReminderAsync(
            "chat-one",
            "take medicine",
            "2030-01-01T11:30",
            default);

        var cancelledFromOtherChat = await service.CancelReminderAsync(
            "chat-two",
            reminder.Id.ToString("N"),
            default);
        var cancelledFromOwningChat = await service.CancelReminderAsync(
            "chat-one",
            reminder.Id.ToString("N"),
            default);
        var remaining = await service.ListRemindersAsync("chat-one", default);

        Assert.IsFalse(cancelledFromOtherChat);
        Assert.IsTrue(cancelledFromOwningChat);
        Assert.AreEqual(0, remaining.Count);
    }

    private static TaskReminderService CreateService(
        InMemoryTaskReminderStore store,
        string timeZoneId = "UTC",
        DateTimeOffset? now = null)
        => new(
            store,
            Microsoft.Extensions.Options.Options.Create(
                new TaskReminderOptions { TimeZoneId = timeZoneId }),
            new FixedTimeProvider(now ?? CurrentTime));

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class InMemoryTaskReminderStore : ITaskReminderStore
    {
        private readonly Dictionary<string, List<AssistantTaskRecord>> _tasks = [];
        private readonly Dictionary<string, List<AssistantReminderRecord>> _reminders = [];

        public Task AddTaskAsync(
            string chatId,
            AssistantTaskRecord task,
            CancellationToken cancellationToken)
        {
            GetChatList(_tasks, chatId).Add(task);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AssistantTaskRecord>> ListTasksAsync(
            string chatId,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<AssistantTaskRecord>>(
                GetChatList(_tasks, chatId).ToArray());

        public Task<bool> CompleteTaskAsync(
            string chatId,
            Guid taskId,
            DateTimeOffset completedAtUtc,
            CancellationToken cancellationToken)
        {
            var tasks = GetChatList(_tasks, chatId);
            var index = tasks.FindIndex(task => task.Id == taskId);
            if (index < 0)
            {
                return Task.FromResult(false);
            }

            tasks[index] = tasks[index] with { CompletedAtUtc = completedAtUtc };
            return Task.FromResult(true);
        }

        public Task<bool> DeleteTaskAsync(
            string chatId,
            Guid taskId,
            CancellationToken cancellationToken)
        {
            var tasks = GetChatList(_tasks, chatId);
            var task = tasks.Find(candidate => candidate.Id == taskId);
            return Task.FromResult(task is not null && tasks.Remove(task));
        }

        public Task AddReminderAsync(
            string chatId,
            AssistantReminderRecord reminder,
            CancellationToken cancellationToken)
        {
            GetChatList(_reminders, chatId).Add(reminder);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AssistantReminderRecord>> ListRemindersAsync(
            string chatId,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<AssistantReminderRecord>>(
                GetChatList(_reminders, chatId).ToArray());

        public Task<bool> CancelReminderAsync(
            string chatId,
            Guid reminderId,
            CancellationToken cancellationToken)
        {
            var reminders = GetChatList(_reminders, chatId);
            var reminder = reminders.Find(candidate => candidate.Id == reminderId);
            return Task.FromResult(reminder is not null && reminders.Remove(reminder));
        }

        public Task RequeueExpiredReminderLeasesAsync(
            DateTimeOffset nowUtc,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<ReminderDeliveryLease?> ClaimNextDueReminderAsync(
            DateTimeOffset nowUtc,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken)
            => Task.FromResult<ReminderDeliveryLease?>(null);

        public Task CompleteReminderDeliveryAsync(
            string chatId,
            Guid reminderId,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task RetryReminderDeliveryAsync(
            string chatId,
            Guid reminderId,
            DateTimeOffset retryAtUtc,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        private static List<T> GetChatList<T>(
            Dictionary<string, List<T>> lists,
            string chatId)
        {
            if (!lists.TryGetValue(chatId, out var list))
            {
                list = [];
                lists.Add(chatId, list);
            }

            return list;
        }
    }
}
