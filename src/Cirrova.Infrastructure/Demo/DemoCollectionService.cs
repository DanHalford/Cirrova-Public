using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Demo;

/// <summary>
/// Handles collection runs for demo organisations. Generates synthetic Azure resource data,
/// costs, and metrics — no real Azure credentials or API calls are made.
/// The existing post-processing pipeline (anomaly detection, recommendations, budgets) runs
/// unmodified against the generated data, so demo orgs see realistic insights.
/// </summary>
public sealed class DemoCollectionService(
    IOrganisationRepository organisationRepository,
    ISnapshotRunRepository snapshotRunRepository,
    IResourceRepository resourceRepository,
    IResourceMetricDataPointRepository metricDataPointRepository,
    IPostProcessingQueue postProcessingQueue,
    IAuditLogger auditLogger,
    ILogger<DemoCollectionService> logger) : Core.Interfaces.ICollectionService
{
    public async Task ExecuteAsync(CollectionRequest request, CancellationToken cancellationToken = default)
    {
        var orgId = request.OrganisationId
            ?? throw new InvalidOperationException("Demo collection runs require an organisation ID.");

        auditLogger.SnapshotRunStarted(request.RunId, request.TriggerSource.ToString(), "Demo Tenancy", orgId);

        var run = await snapshotRunRepository.GetByIdInternalAsync(request.RunId, cancellationToken)
            ?? throw new InvalidOperationException($"SnapshotRun '{request.RunId}' not found.");

        run.Status  = RunStatus.Running;
        run.RunType = request.RunType;
        await snapshotRunRepository.UpdateAsync(run, cancellationToken);

        var now = DateTime.UtcNow;

        try
        {
            var subscriptions = DemoDataGenerator.GetSubscriptions(orgId);
            var allResources  = DemoDataGenerator.GetResources(orgId, subscriptions);
            var allCosts      = DemoDataGenerator.GetDailyCosts(allResources, now, run.Id);
            var allMetrics    = DemoDataGenerator.GetMetricDataPoints(allResources);

            await resourceRepository.BulkUpsertAsync(allResources, cancellationToken);
            logger.LogDebug("Demo run {RunId}: upserted {Count} resources", run.Id, allResources.Count);

            await resourceRepository.BulkUpsertDailyCostsAsync(allCosts, cancellationToken);
            logger.LogDebug("Demo run {RunId}: upserted {Count} daily cost rows", run.Id, allCosts.Count);

            await metricDataPointRepository.BulkUpsertAsync(allMetrics, cancellationToken);
            logger.LogDebug("Demo run {RunId}: upserted {Count} metric data points", run.Id, allMetrics.Count);

            await BackfillMissedRunsAsync(orgId, subscriptions, allResources, allCosts, allMetrics, run, cancellationToken);

            var subIds = new List<string>();

            foreach (var sub in subscriptions)
            {
                var subArmIds  = allResources.Where(r => r.SubscriptionId == sub.SubscriptionId)
                                             .Select(r => r.ArmResourceId)
                                             .ToHashSet(StringComparer.OrdinalIgnoreCase);
                var subResources = allResources.Count(r => r.SubscriptionId == sub.SubscriptionId);
                var subCosts     = allCosts.Count(c => subArmIds.Contains(c.ResourceArmId));
                var subMetrics   = allMetrics.Count(m => subArmIds.Contains(m.ResourceArmId));

                await snapshotRunRepository.AddSubscriptionAsync(new SnapshotRunSubscription
                {
                    Id                       = Guid.NewGuid(),
                    SnapshotRunId            = run.Id,
                    SubscriptionId           = sub.SubscriptionId,
                    SubscriptionName         = sub.Name,
                    ResourcesCollected       = subResources,
                    CostRowsCollected        = subCosts,
                    UtilisationRowsCollected = subMetrics,
                    CompletedAt              = DateTime.UtcNow,
                }, cancellationToken);

                subIds.Add(sub.SubscriptionId);
            }

            run.Status                   = RunStatus.Processing;
            run.ResourcesCollected       = allResources.Count;
            run.CostRowsCollected        = allCosts.Count;
            run.UtilisationRowsCollected = allMetrics.Count;
            await snapshotRunRepository.UpdateAsync(run, cancellationToken);

            await postProcessingQueue.EnqueueAsync(new PostProcessingRequest
            {
                RunId                    = run.Id,
                OrganisationId           = orgId,
                SubscriptionIds          = subIds,
                ResourcesCollected       = run.ResourcesCollected,
                CostRowsCollected        = run.CostRowsCollected,
                UtilisationRowsCollected = run.UtilisationRowsCollected,
            }, cancellationToken);

            logger.LogInformation(
                "Demo run {RunId} complete — {Resources} resources, {Costs} cost rows, {Metrics} metric points queued for post-processing",
                run.Id, allResources.Count, allCosts.Count, allMetrics.Count);
        }
        catch (Exception ex)
        {
            auditLogger.SnapshotRunFailed(run.Id, ex.Message, orgId);
            run.Status       = RunStatus.Failed;
            run.CompletedAt  = DateTime.UtcNow;
            run.ErrorMessage = ex.Message;

            try { await snapshotRunRepository.UpdateAsync(run, cancellationToken); }
            catch (Exception saveEx)
            {
                logger.LogError(saveEx, "Failed to persist Failed status for demo run {RunId}", run.Id);
            }

            throw;
        }
    }

    /// <summary>
    /// If the scheduler was absent (e.g. server restart, bug), fills in synthetic completed
    /// <see cref="SnapshotRun"/> records for every missed interval between the last completed
    /// run and the current one. Data has already been upserted for the full rolling window, so
    /// only the run records themselves need backfilling.
    /// </summary>
    private async Task BackfillMissedRunsAsync(
        Guid orgId,
        IReadOnlyList<DemoDataGenerator.DemoSubscription> subscriptions,
        IReadOnlyList<AzureResourceBase> resources,
        IReadOnlyList<ResourceDailyCost> costs,
        IReadOnlyList<ResourceMetricDataPoint> metrics,
        SnapshotRun currentRun,
        CancellationToken cancellationToken)
    {
        var org = await organisationRepository.GetByIdAsync(orgId, cancellationToken);
        var intervalHours = org?.ScheduleIntervalHours ?? 6;

        // Find the most recent completed run before this one.
        var recent = await snapshotRunRepository.GetRecentAsync(orgId, count: 5, cancellationToken);
        var lastCompleted = recent.FirstOrDefault(r => r.Id != currentRun.Id && r.Status == RunStatus.Completed);
        if (lastCompleted is null)
            return;

        var lastCompletedAt = lastCompleted.CompletedAt ?? lastCompleted.StartedAt;
        var hoursElapsed    = (currentRun.StartedAt - lastCompletedAt).TotalHours;
        var missedSlots     = (int)(hoursElapsed / intervalHours) - 1;

        if (missedSlots <= 0)
            return;

        var gapRuns = DemoDataGenerator.GetGapFillRuns(
            orgId, subscriptions,
            resourceCount:      resources.Count,
            costRowsPerRun:     costs.Count,
            metricPointsPerRun: metrics.Count,
            fromExclusive:      lastCompletedAt,
            toExclusive:        currentRun.StartedAt,
            intervalHours:      intervalHours);

        var runList = gapRuns.Select(t => t.Run).ToList();
        var subList = gapRuns.SelectMany(t => t.Subscriptions).ToList();

        await snapshotRunRepository.CreateRangeAsync(runList, cancellationToken);
        await snapshotRunRepository.AddSubscriptionRangeAsync(subList, cancellationToken);

        logger.LogInformation(
            "Demo run {RunId}: backfilled {Count} missed snapshot run(s) (gap: {Hours:F1}h, interval: {Interval}h)",
            currentRun.Id, runList.Count, hoursElapsed, intervalHours);
    }
}
