using Cirrova.Core.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Cirrova.Api.Background;

/// <summary>
/// Wakes on a configurable interval and kills any snapshot run that has been in-flight
/// for longer than the platform timeout (default 120 minutes). Each timed-out run is
/// marked Failed and an error is written to the platform audit log.
/// </summary>
public sealed class SnapshotRunWatchdogBackgroundService(
    IServiceScopeFactory scopeFactory,
    IAuditLogger auditLogger,
    IConfiguration configuration,
    ILogger<SnapshotRunWatchdogBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Snapshot run watchdog started");

        var timeoutMinutes = configuration.GetValue("Cirrova:Collection:WatchdogTimeoutMinutes", 120);
        var checkInterval  = configuration.GetValue("Cirrova:Collection:WatchdogIntervalMinutes", 5);

        var timeout  = TimeSpan.FromMinutes(Math.Max(1, timeoutMinutes));
        var interval = TimeSpan.FromMinutes(Math.Max(1, checkInterval));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await KillTimedOutRunsAsync(timeout, stoppingToken);
        }

        logger.LogInformation("Snapshot run watchdog stopped");
    }

    private async Task KillTimedOutRunsAsync(TimeSpan timeout, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var runRepo = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();

            var timedOut = await runRepo.MarkTimedOutRunsAsync(timeout, ct);

            foreach (var (runId, organisationId) in timedOut)
            {
                var errorMessage = $"Run exceeded the {(int)timeout.TotalMinutes}-minute platform watchdog timeout and was forcibly terminated.";

                logger.LogError(
                    "Snapshot run {RunId} (org:{OrganisationId}) exceeded the {TimeoutMinutes}-minute watchdog timeout and has been marked as failed",
                    runId, organisationId, (int)timeout.TotalMinutes);

                auditLogger.SnapshotRunFailed(runId, errorMessage, organisationId);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error running snapshot watchdog check");
        }
    }
}
