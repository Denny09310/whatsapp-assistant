using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.AI;

namespace Assistant.Api.Tests;

[TestClass]
public sealed class TaskReminderToolFactoryTests
{
    [TestMethod]
    public void Create_BindsChatIdAndDoesNotExposeItAsToolArgument()
    {
        var service = new TaskReminderService(
            new UnusedTaskReminderStore(),
            Microsoft.Extensions.Options.Options.Create(new TaskReminderOptions()),
            TimeProvider.System);

        var tools = TaskReminderToolFactory.Create(
            "trusted-chat-id",
            "Remind me to buy milk tomorrow",
            service);
        var addTaskTool = tools.Single(tool => tool.Name == "add_task");
        var schema = addTaskTool.JsonSchema.GetRawText();

        Assert.AreEqual(8, tools.Length);
        StringAssert.Contains(schema, "title");
        Assert.IsFalse(schema.Contains("chatId", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void CreateReminderInTool_ExposesIntegerDelayNotChatIdentity()
    {
        var service = new TaskReminderService(
            new UnusedTaskReminderStore(),
            Microsoft.Extensions.Options.Options.Create(new TaskReminderOptions()),
            TimeProvider.System);

        var tool = TaskReminderToolFactory.Create(
                "trusted-chat-id",
                "Remind me to drink water in 5 minutes",
                service)
            .Single(candidate => candidate.Name == "create_reminder_in");
        var schema = tool.JsonSchema.GetRawText();

        StringAssert.Contains(schema, "minutesFromNow");
        Assert.IsFalse(schema.Contains("chatId", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task AddTaskTool_UsesServerBoundChatId()
    {
        var store = new UnusedTaskReminderStore();
        var service = new TaskReminderService(
            store,
            Microsoft.Extensions.Options.Options.Create(new TaskReminderOptions()),
            TimeProvider.System);
        var addTaskTool = TaskReminderToolFactory.Create(
                "trusted-chat-id",
                "Add a task to buy milk",
                service)
            .Single(tool => tool.Name == "add_task");

        await addTaskTool.InvokeAsync(
            new AIFunctionArguments(new Dictionary<string, object?>
            {
                ["title"] = "buy milk"
            }));

        Assert.AreEqual("trusted-chat-id", store.LastChatId);
        Assert.AreEqual("buy milk", store.LastTask?.Title);
    }

    [TestMethod]
    public async Task CreateReminderInTool_ForwardsExactRequestedMinutes()
    {
        var store = new UnusedTaskReminderStore();
        var service = new TaskReminderService(
            store,
            Microsoft.Extensions.Options.Options.Create(new TaskReminderOptions()),
            TimeProvider.System);
        var tool = TaskReminderToolFactory.Create(
                "trusted-chat-id",
                "Remind me to drink water in 5 minutes",
                service)
            .Single(candidate => candidate.Name == "create_reminder_in");

        await tool.InvokeAsync(new AIFunctionArguments(new Dictionary<string, object?>
        {
            ["text"] = "drink water",
            ["minutesFromNow"] = 5
        }));

        Assert.AreEqual("trusted-chat-id", store.LastChatId);
        Assert.IsNotNull(store.LastReminder);
        Assert.AreEqual(TimeSpan.FromMinutes(5), store.LastReminder.DueAtUtc - store.LastReminder.CreatedAtUtc);
    }

    [TestMethod]
    public void ReminderCreationTools_AcknowledgementDoesNotExposeCreationTools()
    {
        var store = new UnusedTaskReminderStore();
        var service = new TaskReminderService(
            store,
            Microsoft.Extensions.Options.Options.Create(new TaskReminderOptions()),
            TimeProvider.System);
        var tools = TaskReminderToolFactory.Create(
            "trusted-chat-id",
            "Okay, I'll remind you in 20 minutes.",
            service);

        Assert.IsFalse(tools.Any(candidate => candidate.Name is "create_reminder" or "create_reminder_in"));
        Assert.IsNull(store.LastReminder);
    }

    private sealed class UnusedTaskReminderStore : ITaskReminderStore
    {
        public string? LastChatId { get; private set; }
        public AssistantTaskRecord? LastTask { get; private set; }
        public AssistantReminderRecord? LastReminder { get; private set; }

        public Task AddTaskAsync(string chatId, AssistantTaskRecord task, CancellationToken cancellationToken)
        {
            LastChatId = chatId;
            LastTask = task;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AssistantTaskRecord>> ListTasksAsync(string chatId, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task<bool> CompleteTaskAsync(string chatId, Guid taskId, DateTimeOffset completedAtUtc, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task<bool> DeleteTaskAsync(string chatId, Guid taskId, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task AddReminderAsync(string chatId, AssistantReminderRecord reminder, CancellationToken cancellationToken)
        {
            LastChatId = chatId;
            LastReminder = reminder;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AssistantReminderRecord>> ListRemindersAsync(string chatId, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task<bool> CancelReminderAsync(string chatId, Guid reminderId, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task RequeueExpiredReminderLeasesAsync(DateTimeOffset nowUtc, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task<ReminderDeliveryLease?> ClaimNextDueReminderAsync(DateTimeOffset nowUtc, TimeSpan leaseDuration, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task CompleteReminderDeliveryAsync(string chatId, Guid reminderId, CancellationToken cancellationToken)
            => throw new NotImplementedException();

        public Task RetryReminderDeliveryAsync(string chatId, Guid reminderId, DateTimeOffset retryAtUtc, CancellationToken cancellationToken)
            => throw new NotImplementedException();
    }
}
