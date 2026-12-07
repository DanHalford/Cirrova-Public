using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;

namespace Cirrova.Api.Background;

/// <summary>
/// Runs once daily at 02:00 UTC and purges data older than each organisation's
/// retention window as determined by <see cref="OrgLicenceEntitlements.RetentionDays"/>.
/// Organisations on Enterprise (null RetentionDays) are skipped — no enforced limit.
/// </summary>
public sealed class DataRetentionBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<DataRetentionBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Data retention service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = GetDelayUntilNextRun();

            logger.LogInformation(
                "Next data retention pass in {Delay:hh\\:mm\\:ss} at {ScheduledAt:u}",
                delay,
                DateTime.UtcNow.Add(delay));

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RunRetentionPassAsync(stoppingToken);
        }

        logger.LogInformation("Data retention service stopped");
    }

    private async Task RunRetentionPassAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orgRepo      = scope.ServiceProvider.GetRequiredService<IOrganisationRepository>();
            var resourceRepo = scope.ServiceProvider.GetRequiredService<IResourceRepository>();
            var anomalyRepo  = scope.ServiceProvider.GetRequiredService<ICostAnomalyRepository>();
            var runRepo      = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();

            var orgs = await orgRepo.GetAllAsync(ct);

            foreach (var org in orgs)
            {
                if (ct.IsCancellationRequested) break;

                var entitlements = OrgLicenceEntitlements.For(org);
                if (entitlements.RetentionDays is null)
                    continue; // Enterprise / Partner — no enforced limit

                try
                {
                    var cutoffDate     = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-entitlements.RetentionDays.Value));
                    var cutoffDateTime = DateTime.UtcNow.AddDays(-entitlements.RetentionDays.Value);

                    var costs     = await resourceRepo.PurgeDailyCostsOlderThanAsync(org.Id, cutoffDate, ct);
                    var anomalies = await anomalyRepo.PurgeOlderThanAsync(org.Id, cutoffDate, ct);
                    var runs      = await runRepo.PurgeCompletedOlderThanAsync(org.Id, cutoffDateTime, ct);

                    if (costs > 0 || anomalies > 0 || runs > 0)
                        logger.LogInformation(
                            "Data retention: org {OrgId} ({OrgName}), cutoff {Cutoff:yyyy-MM-dd} — " +
                            "purged {Costs} cost rows, {Anomalies} anomalies, {Runs} snapshot runs",
                            org.Id, org.Name, cutoffDate, costs, anomalies, runs);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Data retention failed for org {OrgId} ({OrgName})", org.Id, org.Name);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Data retention pass failed");
        }
    }

    /// <summary>Returns the delay until 02:00 UTC today, or tomorrow if that has already passed.</summary>
    private static TimeSpan GetDelayUntilNextRun()
    {
        var now  = DateTime.UtcNow;
        var next = now.Date.AddHours(2);
        if (next <= now)
            next = next.AddDays(1);
        return next - now;
    }
}
