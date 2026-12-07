using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Runs once daily at 02:00 UTC and purges daily costs, anomalies and completed snapshot
/// runs older than <c>Cirrova:Retention:Days</c>. Retention is off (data is kept
/// indefinitely) when the setting is missing or not a positive number.
/// </summary>
public sealed class DataRetentionBackgroundService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<DataRetentionBackgroundService> logger) : BackgroundService
{
    public const string RetentionDaysKey = "Cirrova:Retention:Days";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retentionDays = configuration.GetValue<int?>(RetentionDaysKey);
        if (retentionDays is null or <= 0)
        {
            logger.LogInformation(
                "Data retention is disabled; data is kept indefinitely. Set {Key} to a number of days to enable it",
                RetentionDaysKey);
            return;
        }

        logger.LogInformation("Data retention service started with a {RetentionDays}-day window", retentionDays);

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

            await RunRetentionPassAsync(retentionDays.Value, stoppingToken);
        }

        logger.LogInformation("Data retention service stopped");
    }

    private async Task RunRetentionPassAsync(int retentionDays, CancellationToken ct)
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

                try
                {
                    var cutoffDateTime = DateTime.UtcNow.AddDays(-retentionDays);
                    var cutoffDate     = DateOnly.FromDateTime(cutoffDateTime);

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
