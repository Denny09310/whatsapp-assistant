using Assistant.Api.Options;
using Assistant.Api.Services;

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

    private sealed class UnusedTaskReminderStore : ITaskReminderStore
    {
        public Task AddTaskAsync(string chatId, AssistantTaskRecord task, CancellationToken cancellationToken)
            => throw new NotImplementedException();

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
