using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.AI;

using Microsoft.Extensions.Options;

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

        var tools = TaskReminderToolFactory.Create("trusted-chat-id", service);
        var addTaskTool = tools.Single(tool => tool.Name == "add_task");
        var schema = addTaskTool.JsonSchema.GetRawText();

        Assert.AreEqual(7, tools.Length);
        StringAssert.Contains(schema, "title");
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
        var addTaskTool = TaskReminderToolFactory.Create("trusted-chat-id", service)
            .Single(tool => tool.Name == "add_task");

        await addTaskTool.InvokeAsync(
            new AIFunctionArguments(new Dictionary<string, object?>
            {
                ["title"] = "buy milk"
            }));

        Assert.AreEqual("trusted-chat-id", store.LastChatId);
        Assert.AreEqual("buy milk", store.LastTask?.Title);
    }

    private sealed class UnusedTaskReminderStore : ITaskReminderStore
    {
        public string? LastChatId { get; private set; }
        public AssistantTaskRecord? LastTask { get; private set; }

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
            => throw new NotImplementedException();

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
