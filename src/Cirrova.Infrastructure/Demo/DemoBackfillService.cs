using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Demo;

/// <summary>
/// One-shot backfill for demo organisations. Creates:
/// - A synthetic AzureTenancy + AzureSubscription records (required for the portal's
///   tenancy→subscription→resource query chain to return data)
/// - All 27 demo resources
/// - 6 months of daily cost rows (anomaly lands in the most recent 7 days)
/// - 30 days of hourly metric data points (matching Azure Monitor retention)
/// - ~720 historical SnapshotRun records at the 6-hour schedule cadence
/// - Queues post-processing so anomaly detection and recommendations run after seeding
///
/// All data writes are idempotent — safe to run multiple times.
/// </summary>
public sealed class DemoBackfillService(
    IOrganisationRepository organisationRepository,
    ITenancyRepository tenancyRepository,
    IResourceRepository resourceRepository,
    IResourceMetricDataPointRepository metricDataPointRepository,
    ISnapshotRunRepository snapshotRunRepository,
    IPostProcessingQueue postProcessingQueue,
    ILogger<DemoBackfillService> logger)
{
    private const int DaysOfCostHistory   = 180;
    private const int DaysOfMetricHistory = 30;
    private const int ScheduleIntervalHours = 6;

    public async Task SeedAsync(Guid orgId, CancellationToken cancellationToken = default)
    {
        var org = await organisationRepository.GetByIdAsync(orgId, cancellationToken);
        if (org is null)
            throw new KeyNotFoundException($"Organisation '{orgId}' not found.");
        if (!org.IsDemo)
            throw new InvalidOperationException("SeedAsync may only be called for demo organisations.");

        var now           = DateTime.UtcNow;
        var subscriptions = DemoDataGenerator.GetSubscriptions(orgId);

        // ── Tenancy + subscriptions ──────────────────────────────────────────────
        // The portal queries resources through AzureTenancy → AzureSubscription → resource,
        // so these rows must exist before any data appears in the UI.
        await EnsureTenancyAsync(orgId, subscriptions, now, cancellationToken);

        // ── Resources ────────────────────────────────────────────────────────────
        var resources = DemoDataGenerator.GetResources(orgId, subscriptions);
        await resourceRepository.BulkUpsertAsync(resources, cancellationToken);
        logger.LogInformation("Demo backfill {OrgId}: upserted {Count} resources", orgId, resources.Count);

        // ── Daily costs (6 months; anomaly in last 7 days) ───────────────────────
        var costs = DemoDataGenerator.GetDailyCosts(resources, now, Guid.Empty, DaysOfCostHistory);
        await resourceRepository.BulkUpsertDailyCostsAsync(costs, cancellationToken);
        logger.LogInformation("Demo backfill {OrgId}: upserted {Count} daily cost rows", orgId, costs.Count);

        // ── Metric data points (30 days of hourly buckets) ───────────────────────
        var metrics = DemoDataGenerator.GetHistoricalMetricDataPoints(
            orgId, subscriptions, now, DaysOfMetricHistory);
        await metricDataPointRepository.BulkUpsertAsync(metrics, cancellationToken);
        logger.LogInformation(
            "Demo backfill {OrgId}: upserted {Count} metric data points ({Days} days)",
            orgId, metrics.Count, DaysOfMetricHistory);

        // ── Historical snapshot runs at 6-hour cadence ───────────────────────────
        var historicalRuns = DemoDataGenerator.GetHistoricalRuns(
            orgId, subscriptions,
            resourceCount:      resources.Count,
            costRowsPerRun:     resources.Count * 30,
            metricPointsPerRun: metrics.Count / DaysOfMetricHistory,
            asOf:               now,
            daysBack:           DaysOfCostHistory,
            intervalHours:      ScheduleIntervalHours);

        var runList = historicalRuns.Select(t => t.Run).ToList();
        var subList = historicalRuns.SelectMany(t => t.Subscriptions).ToList();

        await snapshotRunRepository.CreateRangeAsync(runList, cancellationToken);
        await snapshotRunRepository.AddSubscriptionRangeAsync(subList, cancellationToken);

        logger.LogInformation(
            "Demo backfill {OrgId}: inserted {Runs} snapshot runs ({Days} days at {Interval}h intervals)",
            orgId, runList.Count, DaysOfCostHistory, ScheduleIntervalHours);

        // ── Trigger post-processing (anomaly detection + recommendations) ─────────
        // Use the most recent run so post-processing has a valid RunId to reference.
        var latestRun = runList[^1];
        var subIds    = subscriptions.Select(s => s.SubscriptionId).ToList();

        await postProcessingQueue.EnqueueAsync(new PostProcessingRequest
        {
            RunId                    = latestRun.Id,
            OrganisationId           = orgId,
            SubscriptionIds          = subIds,
            ResourcesCollected       = resources.Count,
            CostRowsCollected        = costs.Count,
            UtilisationRowsCollected = metrics.Count,
        }, cancellationToken);

        logger.LogInformation(
            "Demo backfill {OrgId}: queued post-processing for run {RunId}", orgId, latestRun.Id);
    }

    /// <summary>
    /// Creates an <see cref="AzureTenancy"/> and its <see cref="AzureSubscription"/> rows if they
    /// don't already exist. No-ops if a tenancy is already present (idempotent).
    /// </summary>
    private async Task EnsureTenancyAsync(
        Guid orgId,
        IReadOnlyList<DemoDataGenerator.DemoSubscription> subscriptions,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var existing = await tenancyRepository.GetAllEnabledByOrgAsync(orgId, cancellationToken);
        if (existing.Count > 0)
        {
            logger.LogDebug("Demo backfill {OrgId}: tenancy already exists ({TenancyId})", orgId, existing[0].Id);
            return;
        }

        // Derive a stable fake Azure tenant ID from the org GUID so re-seeding produces the same value.
        var bytes = orgId.ToByteArray();
        bytes[0] ^= 0xC0;
        bytes[1] ^= 0xFF;
        bytes[6] ^= 0xEE;
        var fakeTenantId = new Guid(bytes).ToString();

        var firstSeen = now.AddDays(-DaysOfCostHistory);

        var tenancy = await tenancyRepository.AddAsync(new AzureTenancy
        {
            Id               = Guid.NewGuid(),
            OrganisationId   = orgId,
            Name             = "Nexora Corp",
            AzureTenantId    = fakeTenantId,
            IsEnabled        = true,
            CreatedAt        = firstSeen,
            CredentialStatus = CredentialStatus.Unknown,
        }, cancellationToken);

        logger.LogInformation(
            "Demo backfill {OrgId}: created demo tenancy {TenancyId} (fake Azure tenant ID {FakeTenantId})",
            orgId, tenancy.Id, fakeTenantId);

        await tenancyRepository.UpsertSubscriptionsAsync(
            tenancy.Id,
            subscriptions.Select(s => (s.SubscriptionId, s.Name)).ToList(),
            cancellationToken);

        logger.LogInformation(
            "Demo backfill {OrgId}: upserted {Count} demo subscriptions", orgId, subscriptions.Count);
    }
}
