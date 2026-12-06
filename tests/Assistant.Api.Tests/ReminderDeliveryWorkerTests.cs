using System.Net;
using System.Net.Http.Json;

using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.Logging.Abstractions;

namespace Assistant.Api.Tests;

[TestClass]
public sealed class ReminderDeliveryWorkerTests
{
    private static readonly DateTimeOffset Now =
        new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [TestMethod]
    public async Task ProcessDueReminders_SendsToOwningChatAndAcknowledges()
    {
        var store = new DeliveryStore(new ReminderDeliveryLease(
            "origin-chat",
            new AssistantReminderRecord(
                Guid.NewGuid(),
                "take medicine",
                Now.AddHours(-1),
                Now.AddMinutes(-1)),
            Now.AddMinutes(2)));
        var handler = new RecordingHandler(HttpStatusCode.OK);
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://waha/api/")
        };
        var wahaClient = new WahaClient(
            httpClient,
            Microsoft.Extensions.Options.Options.Create(new WahaOptions()));
        var worker = CreateWorker(store, wahaClient);

        await worker.ProcessDueRemindersAsync(default);

        Assert.AreEqual("http://waha/api/sendText", handler.RequestUri?.ToString());
        Assert.IsNotNull(handler.RequestBody);
        Assert.AreEqual("origin-chat", handler.RequestBody.ChatId);
        Assert.AreEqual("default", handler.RequestBody.Session);
        Assert.AreEqual("⏰ Reminder: take medicine", handler.RequestBody.Text);
        Assert.AreEqual(("origin-chat", store.Claimed!.Reminder.Id), store.Completed);
        Assert.IsNull(store.Retried);
    }

    [TestMethod]
    public async Task ProcessDueReminders_WahaFailureSchedulesRetry()
    {
        var reminderId = Guid.NewGuid();
        var store = new DeliveryStore(new ReminderDeliveryLease(
            "origin-chat",
            new AssistantReminderRecord(
                reminderId,
                "call home",
                Now.AddHours(-1),
                Now.AddMinutes(-1)),
            Now.AddMinutes(2)));
        using var httpClient = new HttpClient(new RecordingHandler(HttpStatusCode.ServiceUnavailable))
        {
            BaseAddress = new Uri("http://waha/api/")
        };
        var worker = CreateWorker(
            store,
            new WahaClient(
                httpClient,
                Microsoft.Extensions.Options.Options.Create(new WahaOptions())));

        await worker.ProcessDueRemindersAsync(default);

        Assert.AreEqual(("origin-chat", reminderId), store.Retried?.Reminder);
        Assert.AreEqual(Now.AddMinutes(1), store.Retried?.RetryAtUtc);
        Assert.IsNull(store.Completed);
    }

    private static ReminderDeliveryWorker CreateWorker(
        DeliveryStore store,
        WahaClient wahaClient)
        => new(
            store,
            wahaClient,
            new FixedTimeProvider(Now),
            NullLogger<ReminderDeliveryWorker>.Instance);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class RecordingHandler(HttpStatusCode statusCode) : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public SendTextRequest? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            RequestBody = await request.Content!.ReadFromJsonAsync<SendTextRequest>(
                cancellationToken: cancellationToken);
            return new HttpResponseMessage(statusCode);
        }
    }

    private sealed record SendTextRequest(string Session, string ChatId, string Text);

    private sealed class DeliveryStore(ReminderDeliveryLease? lease) : ITaskReminderStore
    {
        public ReminderDeliveryLease? Lease { get; private set; } = lease;
        public ReminderDeliveryLease? Claimed { get; private set; }
        public (string ChatId, Guid ReminderId)? Completed { get; private set; }
        public ((string ChatId, Guid Reminder) Reminder, DateTimeOffset RetryAtUtc)? Retried { get; private set; }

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
            => Task.CompletedTask;

        public Task<ReminderDeliveryLease?> ClaimNextDueReminderAsync(
            DateTimeOffset nowUtc,
            TimeSpan leaseDuration,
            CancellationToken cancellationToken)
        {
            Claimed ??= Lease;
            var claimed = Lease;
            Lease = null;
            return Task.FromResult(claimed);
        }

        public Task CompleteReminderDeliveryAsync(string chatId, Guid reminderId, CancellationToken cancellationToken)
        {
            Completed = (chatId, reminderId);
            return Task.CompletedTask;
        }

        public Task RetryReminderDeliveryAsync(
            string chatId,
            Guid reminderId,
            DateTimeOffset retryAtUtc,
            CancellationToken cancellationToken)
        {
            Retried = ((chatId, reminderId), retryAtUtc);
            return Task.CompletedTask;
        }
    }
}
