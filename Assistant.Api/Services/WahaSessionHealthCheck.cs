using System.Text.Json;

using Assistant.Api.Options;
using Assistant.Api.Services;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Assistant.Api.HealthChecks;

/// <summary>Checks that the configured WAHA session can receive and send messages.</summary>
internal sealed class WahaSessionHealthCheck(
    IServiceScopeFactory serviceScopeFactory,
    IOptions<WahaOptions> options) : IHealthCheck
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.WebhookSecret))
        {
            return HealthCheckResult.Unhealthy(
                "The WAHA webhook secret is not configured.");
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        timeoutSource.CancelAfter(Timeout);

        try
        {
            using var scope = serviceScopeFactory.CreateScope();
            var wahaClient = scope.ServiceProvider.GetRequiredService<WahaClient>();
            var sessionStatus = await wahaClient.GetSessionStatusAsync(
                timeoutSource.Token);

            return string.Equals(
                sessionStatus,
                "WORKING",
                StringComparison.OrdinalIgnoreCase)
                    ? HealthCheckResult.Healthy("The WAHA session is working.")
                    : HealthCheckResult.Unhealthy(
                        $"The WAHA session status is '{sessionStatus ?? "unknown"}'.");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return HealthCheckResult.Unhealthy("The WAHA health check timed out.");
        }
        catch (HttpRequestException exception)
        {
            return HealthCheckResult.Unhealthy(
                "The WAHA API is unavailable.",
                exception);
        }
        catch (JsonException exception)
        {
            return HealthCheckResult.Unhealthy(
                "The WAHA API returned an invalid session response.",
                exception);
        }
    }
}