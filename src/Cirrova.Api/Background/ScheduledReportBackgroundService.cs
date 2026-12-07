using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Reporting;

namespace Cirrova.Api.Background;

/// <summary>
/// Runs once per hour at the UTC hour boundary and enqueues any scheduled reports
/// that are due to run. A report is considered due when:
/// <list type="bullet">
///   <item>Its scheduled UTC hour matches the current hour.</item>
///   <item>
///     It has not already completed successfully in the current scheduling period
///     (today for Daily, this week's scheduled day for Weekly, this month for Monthly).
///   </item>
/// </list>
/// </summary>
public sealed class ScheduledReportBackgroundService(
    IReportQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledReportBackgroundService> logger) : BackgroundService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Scheduled report service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = GetDelayUntilNextHour();

            logger.LogInformation(
                "Next scheduled report check in {Delay:hh\\:mm\\:ss} at {ScheduledAt:u}",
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

            await CheckAndEnqueueDueReportsAsync(stoppingToken);
        }

        logger.LogInformation("Scheduled report service stopped");
    }

    private async Task CheckAndEnqueueDueReportsAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var reportRepository = scope.ServiceProvider.GetRequiredService<IReportRepository>();

            var now     = DateTime.UtcNow;
            var reports = await reportRepository.GetEnabledScheduledReportsAsync(ct);

            foreach (var report in reports)
            {
                try
                {
                    if (!IsReportDue(report, now))
                        continue;

                    var run = new ReportRun
                    {
                        Id                 = Guid.NewGuid(),
                        ReportId           = report.Id,
                        TriggeredByUserId  = null,
                        Status             = ReportStatus.Pending,
                        QueuedAt           = now
                    };

                    await reportRepository.CreateRunAsync(run, ct);
                    await queue.EnqueueAsync(run.Id, ct);

                    logger.LogInformation(
                        "Scheduled report run {RunId} enqueued for report {ReportId} ({ReportName})",
                        run.Id, report.Id, report.Name);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Failed to enqueue scheduled run for report {ReportId}", report.Id);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed during scheduled report check");
        }
    }

    /// <summary>
    /// Returns <c>true</c> if the report should be enqueued at <paramref name="now"/>.
    /// </summary>
    private static bool IsReportDue(Report report, DateTime now)
    {
        if (report.ScheduleJson is null)
            return false;

        ReportSchedule? schedule;
        try
        {
            schedule = JsonSerializer.Deserialize<ReportSchedule>(report.ScheduleJson, JsonOptions);
        }
        catch
        {
            return false;
        }

        if (schedule is null || now.Hour != schedule.HourUtc)
            return false;

        // Find the most recent completed run (loaded by GetEnabledScheduledReportsAsync).
        var lastCompleted = report.Runs
            .Where(r => r.Status == ReportStatus.Completed && r.CompletedAt.HasValue)
            .OrderByDescending(r => r.CompletedAt)
            .FirstOrDefault();

        return schedule.Frequency switch
        {
            ReportFrequency.Daily =>
                // Due if no completed run today
                lastCompleted?.CompletedAt?.Date < now.Date || lastCompleted is null,

            ReportFrequency.Weekly =>
                // Due if today is the scheduled day-of-week and no completed run this week on/after that day
                (int)now.DayOfWeek == (schedule.DayOfWeek ?? 0) &&
                (lastCompleted?.CompletedAt?.Date < now.Date.AddDays(-(int)now.DayOfWeek + (schedule.DayOfWeek ?? 0))
                 || lastCompleted is null),

            ReportFrequency.Monthly =>
                // Due if today is the scheduled day of month and no completed run this calendar month
                now.Day == Math.Min(schedule.DayOfMonth ?? 1, DateTime.DaysInMonth(now.Year, now.Month)) &&
                (lastCompleted?.CompletedAt?.Month != now.Month
                 || lastCompleted?.CompletedAt?.Year != now.Year
                 || lastCompleted is null),

            _ => false
        };
    }

    /// <summary>Returns the delay until the start of the next UTC hour.</summary>
    private static TimeSpan GetDelayUntilNextHour()
    {
        var now  = DateTime.UtcNow;
        var next = now.Date.AddHours(now.Hour + 1);
        return next - now;
    }
}
