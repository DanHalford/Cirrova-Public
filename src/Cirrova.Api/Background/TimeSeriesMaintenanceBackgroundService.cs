using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.TimeSeries;

namespace Cirrova.Api.Background;

/// <summary>
/// Looks after the time-series tables (<c>ResourceMetricDataPoints</c>, <c>ApplicationLogs</c>).
/// At startup, and daily at 02:30 UTC until it succeeds, it converts them to TimescaleDB
/// hypertables with compression and retention policies when the extension is available.
/// Without TimescaleDB it deletes expired rows at 02:30 UTC each day instead. Retention comes
/// from <c>Cirrova:TimeSeries</c>.
/// </summary>
public sealed class TimeSeriesMaintenanceBackgroundService(
    IServiceScopeFactory scopeFactory,
    TimeSeriesOptions options,
    ILogger<TimeSeriesMaintenanceBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var timescale = await TryInitialiseAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(GetDelayUntilNextRun(), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (!timescale)
                timescale = await TryInitialiseAsync(stoppingToken);

            if (!timescale)
                await PurgeAsync(stoppingToken);
        }
    }

    private async Task<bool> TryInitialiseAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CirrovaDbContext>();
            return await TimescaleInitializer.InitialiseAsync(db, options, logger, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Time-series set-up failed; it will be retried at the next daily run");
            return false;
        }
    }

    private async Task PurgeAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<CirrovaDbContext>();
            var (metrics, logs) = await TimescaleInitializer.PurgeExpiredAsync(db, options, ct);
            if (metrics > 0 || logs > 0)
                logger.LogInformation(
                    "Time-series retention purged {Metrics} metric data points and {Logs} log entries", metrics, logs);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Time-series retention pass failed");
        }
    }

    /// <summary>Returns the delay until 02:30 UTC today, or tomorrow if that has already passed.</summary>
    private static TimeSpan GetDelayUntilNextRun()
    {
        var now  = DateTime.UtcNow;
        var next = now.Date.AddHours(2).AddMinutes(30);
        if (next <= now)
            next = next.AddDays(1);
        return next - now;
    }
}
