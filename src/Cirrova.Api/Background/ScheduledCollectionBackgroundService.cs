using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Api.Background;

/// <summary>
/// Wakes every minute and enqueues a scheduled snapshot collection run for each organisation
/// whose assigned time slot falls in the current minute. Each organisation runs on its own
/// <see cref="Organisation.ScheduleIntervalHours"/> cadence, offset by
/// <see cref="Organisation.ScheduleOffsetMinutes"/> from UTC midnight, so that load is spread
/// evenly across the day rather than spiking at a single 6-hour boundary.
/// </summary>
public sealed class ScheduledCollectionBackgroundService(
    ICollectionQueue queue,
    IServiceScopeFactory scopeFactory,
    IAuditLogger auditLogger,
    ILogger<ScheduledCollectionBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Scheduled collection service started (per-organisation scheduling)");

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = GetDelayUntilNextMinute();

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await TriggerDueOrgsAsync(stoppingToken);
        }

        logger.LogInformation("Scheduled collection service stopped");
    }

    private async Task TriggerDueOrgsAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var orgRepo      = scope.ServiceProvider.GetRequiredService<IOrganisationRepository>();
            var tenancyRepo  = scope.ServiceProvider.GetRequiredService<ITenancyRepository>();
            var runRepo      = scope.ServiceProvider.GetRequiredService<ISnapshotRunRepository>();

            var orgs = await orgRepo.GetAllAsync(ct);
            if (orgs.Count == 0)
                return;

            var enabledTenancyOrgIds = (await tenancyRepo.GetAllEnabledAsync(ct))
                .Select(t => t.OrganisationId)
                .ToHashSet();

            // Current position within the day in whole minutes (UTC).
            var now           = DateTime.UtcNow;
            var minuteOfDay   = (int)now.TimeOfDay.TotalMinutes;

            foreach (var org in orgs.Where(o => o.IsEnabled && enabledTenancyOrgIds.Contains(o.Id)))
            {
                var intervalMinutes = org.ScheduleIntervalHours * 60;
                if (intervalMinutes <= 0)
                    continue;

                // An org is due when the current minute-of-day, modulo the interval, equals its offset.
                if (minuteOfDay % intervalMinutes != org.ScheduleOffsetMinutes)
                    continue;

                await TriggerRunForOrgAsync(org, runRepo, ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Error checking scheduled collection runs");
        }
    }

    private async Task TriggerRunForOrgAsync(
        Organisation org,
        ISnapshotRunRepository runRepo,
        CancellationToken ct)
    {
        try
        {
            var run = new SnapshotRun
            {
                Id               = Guid.NewGuid(),
                OrganisationId   = org.Id,
                TenancyId        = null,
                StartedAt        = DateTime.UtcNow,
                Status           = RunStatus.Pending,
                TriggerSource    = TriggerSource.Scheduled,
                RunType          = RunType.Standard,
                ResourcesCollected = 0,
                CostRowsCollected  = 0,
                Subscriptions    = []
            };

            await runRepo.CreateAsync(run, ct);

            await queue.EnqueueAsync(new CollectionRequest
            {
                RunId          = run.Id,
                OrganisationId = org.Id,
                TenancyId      = null,
                TriggerSource  = TriggerSource.Scheduled,
                RunType        = RunType.Standard
            }, ct);

            auditLogger.SnapshotRunTriggered(run.Id, "Scheduled", tenancyName: null, organisationId: org.Id);
            logger.LogInformation(
                "Scheduled collection run {RunId} enqueued for organisation {OrgId} ({OrgName})",
                run.Id, org.Id, org.Name);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex,
                "Failed to enqueue scheduled collection run for organisation {OrgId} ({OrgName})",
                org.Id, org.Name);
        }
    }

    /// <summary>
    /// Returns the time remaining until the start of the next UTC minute boundary.
    /// </summary>
    private static TimeSpan GetDelayUntilNextMinute()
    {
        var now  = DateTime.UtcNow;
        var next = now.Date.AddMinutes((int)now.TimeOfDay.TotalMinutes + 1);
        return next - now;
    }
}
