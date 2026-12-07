using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Background;

/// <summary>
/// Sends the weekly insight and anomaly digest to each subscriber at 00:00 on Monday in
/// their own time zone.
///
/// The pass runs every 15 minutes rather than hourly because several time zones are offset
/// by 30 or 45 minutes, so an hourly tick would deliver late for those users. Each pass is
/// cheap: it is a single query for subscribers, and the per-user work is skipped unless the
/// recipient's local Monday boundary has passed since their last digest.
/// </summary>
public sealed class WeeklyDigestBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<WeeklyDigestBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Weekly digest service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(GetDelayUntilNextTick(), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var digest = scope.ServiceProvider.GetRequiredService<IWeeklyDigestService>();
                await digest.RunPassAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Weekly digest pass failed");
            }
        }

        logger.LogInformation("Weekly digest service stopped");
    }

    /// <summary>Returns the delay until the next quarter-hour boundary.</summary>
    private static TimeSpan GetDelayUntilNextTick()
    {
        var now = DateTime.UtcNow;
        var ticksPerInterval = Interval.Ticks;
        var next = new DateTime(((now.Ticks / ticksPerInterval) + 1) * ticksPerInterval, DateTimeKind.Utc);
        return next - now;
    }
}
