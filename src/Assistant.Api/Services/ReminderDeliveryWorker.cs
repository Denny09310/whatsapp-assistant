namespace Assistant.Api.Services;

/// <summary>Delivers scheduled reminders through the originating WhatsApp chat.</summary>
internal sealed class ReminderDeliveryWorker(
    ITaskReminderStore store,
    WahaClient wahaClient,
    TimeProvider timeProvider,
    ILogger<ReminderDeliveryWorker> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DeliveryLeaseDuration = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessDueRemindersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Reminder delivery polling failed.");
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    internal async Task ProcessDueRemindersAsync(CancellationToken cancellationToken)
    {
        var nowUtc = timeProvider.GetUtcNow();
        await store.RequeueExpiredReminderLeasesAsync(nowUtc, cancellationToken);

        while (!cancellationToken.IsCancellationRequested)
        {
            var lease = await store.ClaimNextDueReminderAsync(
                timeProvider.GetUtcNow(),
                DeliveryLeaseDuration,
                cancellationToken);
            if (lease is null)
            {
                return;
            }

            try
            {
                await wahaClient.SendTextAsync(
                    lease.ChatId,
                    $"⏰ Reminder: {lease.Reminder.Text}",
                    cancellationToken: cancellationToken);
                await store.CompleteReminderDeliveryAsync(
                    lease.ChatId,
                    lease.Reminder.Id,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Failed to deliver reminder {ReminderId} to chat {ChatId}; it will be retried.",
                    lease.Reminder.Id,
                    lease.ChatId);

                await store.RetryReminderDeliveryAsync(
                    lease.ChatId,
                    lease.Reminder.Id,
                    timeProvider.GetUtcNow() + RetryDelay,
                    cancellationToken);
            }
        }
    }
}
