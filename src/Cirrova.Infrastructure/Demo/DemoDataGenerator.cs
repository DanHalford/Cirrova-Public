using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Demo;

/// <summary>
/// Generates deterministic synthetic Azure data for demo organisations.
/// All output is keyed on the organisation GUID, so structure is stable across runs
/// while day-to-day cost and metric variation is applied via seeded noise.
///
/// Resource catalogue spans three fake subscriptions (Nexora Production, Nexora Dev &amp; Test,
/// Shared Services) under the "Nexora Corp" Azure tenancy. Includes active resources,
/// orphaned/forgotten resources, recently-added resources, and soft-deleted resources
/// representing rogue provisioning that was cleaned up during the 180-day window.
///
/// Cost anomaly: prod-background-jobs spikes 10× in the most recent 7 days, which
/// reliably triggers a High-severity anomaly on first post-processing pass.
/// Cost noise is flat (±2%) for fixed-priced resources (VMs, App Plans, Redis, SQL)
/// and variable (±12%) for consumption-based services, matching real billing behaviour.
/// </summary>
public static class DemoDataGenerator
{
    public record DemoSubscription(string SubscriptionId, string Name);

    // ── Subscription catalogue ───────────────────────────────────────────────────

    public static IReadOnlyList<DemoSubscription> GetSubscriptions(Guid orgId) =>
    [
        new(DeriveSubId(orgId, 0), "Nexora Production"),
        new(DeriveSubId(orgId, 1), "Nexora Dev & Test"),
        new(DeriveSubId(orgId, 2), "Shared Services"),
    ];

    // ── Resource catalogue ───────────────────────────────────────────────────────

    public static IReadOnlyList<AzureResourceBase> GetResources(
        Guid orgId, IReadOnlyList<DemoSubscription> subs, DateTime? asOf = null)
    {
        var (prod, dev, shared) = (subs[0], subs[1], subs[2]);
        var now = asOf ?? DateTime.UtcNow;

        return
        [
            // ── Production — API tier (rg-nexora-prod-api) ───────────────────────
            MkVm(prod, "rg-nexora-prod-api", "prod-web-01", "Standard_D4s_v3", "Windows",
                baseCpu: 42, nightCpu: 8, availMemMb: 8500,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 101),

            MkVm(prod, "rg-nexora-prod-api", "prod-web-02", "Standard_D4s_v3", "Windows",
                baseCpu: 38, nightCpu: 7, availMemMb: 9200,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 102),

            // Scale-out — added during a traffic surge ~45 days ago
            MkVm(prod, "rg-nexora-prod-api", "prod-web-03", "Standard_D4s_v3", "Windows",
                baseCpu: 40, nightCpu: 7, availMemMb: 8800,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-45), now, seed: 104),

            MkVm(prod, "rg-nexora-prod-api", "prod-api-01", "Standard_D4s_v3", "Linux",
                baseCpu: 61, nightCpu: 12, availMemMb: 6800,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 103),

            MkAppPlan(prod, "rg-nexora-prod-api", "prod-asp", "P2v3", "Windows", apps: 2,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 301),

            MkAppService(prod, "rg-nexora-prod-api", "prod-api-app", "prod-asp", "P2v3",
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 302),

            // Anomaly target — cost spikes 10× in the last 7 days
            MkFunctionApp(prod, "rg-nexora-prod-api", "prod-background-jobs", "prod-asp",
                isAnomalyTarget: true,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-420), now, seed: 303),

            // ── Production — Data platform (rg-data-platform) ────────────────────
            MkSql(prod, "rg-data-platform", "prod-sqlsrv", "prod-db",
                edition: "GeneralPurpose", slo: "GP_Gen5_4", isVCore: true,
                maxSizeGb: 500, skuCapacity: 4,
                tags: ProdDataTags, firstSeen: now.AddDays(-420), now, seed: 201),

            MkSql(prod, "rg-data-platform", "prod-sqlsrv", "prod-reporting-db",
                edition: "Standard", slo: "S3", isVCore: false,
                maxSizeGb: 250, skuCapacity: 100,
                tags: ProdDataTags, firstSeen: now.AddDays(-390), now, seed: 202),

            MkRedis(prod, "rg-data-platform", "prod-cache", "Standard", "C2",
                tags: ProdDataTags, firstSeen: now.AddDays(-420), now, seed: 203),

            MkStorage(prod, "rg-data-platform", "prodstoragedata", "StorageV2", "Standard_LRS", "Hot",
                usedBytes: 850L * 1024 * 1024 * 1024,
                tags: ProdDataTags, firstSeen: now.AddDays(-420), now, seed: 204),

            // ── Production — Analytics & monitoring (rg-analytics-core) ──────────
            MkAks(prod, "rg-analytics-core", "prod-k8s", "1.30.5", "Standard_D4s_v3",
                tags: ProdPlatformTags, firstSeen: now.AddDays(-300), now, seed: 401),

            MkDisk(prod, "rg-analytics-core", "prod-k8s-node-01-disk", "Premium_LRS", 128,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-300), now, seed: 411),

            MkDisk(prod, "rg-analytics-core", "prod-k8s-node-02-disk", "Premium_LRS", 128,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-300), now, seed: 412),

            MkDisk(prod, "rg-analytics-core", "prod-k8s-node-03-disk", "Premium_LRS", 128,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-300), now, seed: 413),

            MkStorage(prod, "rg-analytics-core", "prodstoragebackups", "StorageV2", "Standard_GRS", "Cool",
                usedBytes: 4200L * 1024 * 1024 * 1024,
                tags: ProdOpsTags, firstSeen: now.AddDays(-420), now, seed: 205),

            MkLogAnalytics(prod, "rg-analytics-core", "prod-logs", "PerGB2018", retentionDays: 30,
                tags: ProdOpsTags, firstSeen: now.AddDays(-420)),

            // ── Development (rg-nexora-dev) ───────────────────────────────────────
            MkVm(dev, "rg-nexora-dev", "dev-build-agent", "Standard_B2ms", "Linux",
                baseCpu: 35, nightCpu: 5, availMemMb: 3200,
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 501,
                expiresAt: now.AddDays(15)),

            MkVm(dev, "rg-nexora-dev", "dev-jumpbox", "Standard_B2ms", "Windows",
                baseCpu: 5, nightCpu: 1, availMemMb: 7200,
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 502,
                expiresAt: now.AddDays(1)),

            MkSql(dev, "rg-nexora-dev", "dev-sqlsrv", "dev-db",
                edition: "Standard", slo: "S1", isVCore: false,
                maxSizeGb: 250, skuCapacity: 20,
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 503),

            MkStorage(dev, "rg-nexora-dev", "devstoragedata", "StorageV2", "Standard_LRS", "Hot",
                usedBytes: 42L * 1024 * 1024 * 1024,
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 204),

            MkRedis(dev, "rg-nexora-dev", "dev-cache", "Standard", "C1",
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 504),

            MkAppPlan(dev, "rg-nexora-dev", "dev-asp", "B1", "Windows", apps: 1,
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 505),

            MkAppService(dev, "rg-nexora-dev", "dev-api-app", "dev-asp", "B1",
                tags: DevPlatformTags, firstSeen: now.AddDays(-270), now, seed: 506),

            // New feature-branch staging environment added ~28 days ago
            MkAppService(dev, "rg-nexora-dev", "dev-staging-api", "dev-asp", "B1",
                tags: TestPlatformTags, firstSeen: now.AddDays(-28), now, seed: 507),

            // ── Shared Services (rg-shared-infra) ────────────────────────────────
            MkStorage(shared, "rg-shared-infra", "sharedlogsarchive", "StorageV2", "Standard_GRS", "Cool",
                usedBytes: 12_000L * 1024 * 1024 * 1024,
                tags: SharedOpsTags, firstSeen: now.AddDays(-420), now, seed: 601),

            MkStorage(shared, "rg-shared-infra", "sharedartifacts", "StorageV2", "Standard_LRS", "Hot",
                usedBytes: 85L * 1024 * 1024 * 1024,
                tags: SharedOpsTags, firstSeen: now.AddDays(-420), now, seed: 602),

            MkLogAnalytics(shared, "rg-shared-infra", "shared-platform-logs", "PerGB2018", retentionDays: 90,
                tags: SharedOpsTags, firstSeen: now.AddDays(-420)),

            MkRecoveryVault(shared, "rg-shared-infra", "shared-backup-vault",
                tags: SharedOpsTags, firstSeen: now.AddDays(-420)),

            // ── Orphaned & forgotten resources (3 years of organisational mess) ─────
            // Unattached managed disks — left behind after VM deletions / resize events
            MkUnattachedDisk(prod, "rg-nexora-prod-api", "prod-webapp-data-disk-old",
                "Premium_LRS", 1024,
                tags: ProdPlatformTags, firstSeen: now.AddDays(-410), now),

            MkUnattachedDisk(dev, "rg-nexora-dev", "dev-old-disk-01",
                "Premium_LRS", 256,
                tags: DevPlatformTags, firstSeen: now.AddDays(-180), now),

            MkUnattachedDisk(dev, "rg-nexora-dev", "dev-old-disk-02",
                "Standard_LRS", 512,
                tags: UntaggedTags, firstSeen: now.AddDays(-260), now),

            // Stopped (non-deallocated) VM — perf test environment, still charging compute
            MkVm(dev, "rg-nexora-dev", "dev-perf-test", "Standard_D8s_v3", "Windows",
                baseCpu: 0, nightCpu: 0, availMemMb: 500,
                tags: TestPlatformTags, firstSeen: now.AddDays(-95), now, seed: 551,
                status: "stopped"),

            // Unattached public IPs — orphaned from old load balancers / VPN gateways
            MkPublicIp(prod, "rg-nexora-prod-api", "pip-prod-api-old",
                tags: ProdPlatformTags, firstSeen: now.AddDays(-320), now),
            MkPublicIp(shared, "rg-shared-infra", "pip-shared-vpn-legacy",
                tags: SharedOpsTags, firstSeen: now.AddDays(-420), now),
            MkPublicIp(dev, "rg-nexora-dev", "pip-dev-jumpbox-old",
                tags: NoOwnerTags, firstSeen: now.AddDays(-200), now),

            // Old disk snapshots — taken for one-off backups, never cleaned up
            MkSnapshot(prod, "rg-data-platform", "snap-prod-db-jan-2024",
                sizeGb: 500, storageType: "Standard_LRS",
                createdAt: now.AddDays(-470),
                tags: LegacyTags, firstSeen: now.AddDays(-470), now),
            MkSnapshot(prod, "rg-data-platform", "snap-prod-db-jun-2024",
                sizeGb: 500, storageType: "Standard_LRS",
                createdAt: now.AddDays(-335),
                tags: ProdDataTags, firstSeen: now.AddDays(-335), now),
            MkSnapshot(prod, "rg-nexora-prod-api", "snap-prod-web-nov-2024",
                sizeGb: 128, storageType: "Standard_LRS",
                createdAt: now.AddDays(-175),
                tags: ProdPlatformTags, firstSeen: now.AddDays(-175), now),

            // ── Soft-deleted resources (rogue / transient; historical costs preserved) ───
            // GPU VM — dev spun up for ML experiment without approval; ran 25 days, then cleaned up
            MkDeletedVm(dev, "rg-nexora-dev", "dev-gpu-experiment", "Standard_NC4as_T4_v3", "Linux",
                tags: RogueTags, firstSeen: now.AddDays(-75), deletedAt: now.AddDays(-50)),

            // Temporary SQL DB created for a one-off data migration; deleted once migration finished
            MkDeletedSql(dev, "rg-nexora-dev", "dev-sqlsrv", "dev-temp-migration-db",
                edition: "Standard", slo: "S2", isVCore: false, maxSizeGb: 100, skuCapacity: 50,
                tags: TempDataTags, firstSeen: now.AddDays(-110), deletedAt: now.AddDays(-80)),

            // Load-test VMs — stood up for a Q2 load-test campaign, deleted after 10 days
            MkDeletedVm(dev, "rg-nexora-dev", "dev-load-test-01", "Standard_D4s_v3", "Linux",
                tags: LoadTestTags, firstSeen: now.AddDays(-14), deletedAt: now.AddDays(-4)),
            MkDeletedVm(dev, "rg-nexora-dev", "dev-load-test-02", "Standard_D4s_v3", "Linux",
                tags: LoadTestTags, firstSeen: now.AddDays(-14), deletedAt: now.AddDays(-4)),

            // ── Cycling resources (state evolves with wall-clock time) ─────────────
            .. GetCyclingResources(subs, now),
        ];
    }

    // ── Cycling resource pool ────────────────────────────────────────────────────

    private record CyclingVmDef(string Name, string VmSize, string Os, string Tags, int PhaseOffset);

    // Six rogue VMs cycling on a 90-day schedule (30 active → 15 recently-deleted → 45 absent).
    // Phase offsets are staggered every 15 days so 1-2 are always active, 0-1 recently deleted.
    private static readonly IReadOnlyList<CyclingVmDef> CyclingVmPool =
    [
        new("dev-analytics-vm",  "Standard_D4s_v3",     "Linux",   RogueTags,   0),
        new("dev-ml-sandbox",    "Standard_NC4as_T4_v3", "Linux",   RogueTags,  15),
        new("dev-chaos-agent",   "Standard_B4ms",        "Windows", LoadTestTags, 30),
        new("dev-sandbox-02",    "Standard_B4ms",        "Linux",   LoadTestTags, 45),
        new("dev-perf-runner",   "Standard_D8s_v3",      "Linux",   LoadTestTags, 60),
        new("dev-legacy-vm",     "Standard_B2ms",        "Windows", RogueTags,  75),
    ];

    /// <summary>
    /// Returns rogue dev VMs whose lifecycle state depends on the current date.
    /// Each VM cycles through active → recently-deleted → absent on a 90-day schedule,
    /// staggered so there is always ongoing churn visible in the resource inventory.
    /// </summary>
    private static IReadOnlyList<AzureResourceBase> GetCyclingResources(
        IReadOnlyList<DemoSubscription> subs, DateTime asOf)
    {
        var dev = subs[1];

        const int cycleLen    = 90;
        const int activeDays  = 30;
        const int deletedDays = 15;
        // Days activeDays+deletedDays … cycleLen: resource is fully absent (not returned)

        var epoch          = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var daysSinceEpoch = (int)(asOf.Date - epoch.Date).TotalDays;

        var result = new List<AzureResourceBase>();

        foreach (var vm in CyclingVmPool)
        {
            var phase = (daysSinceEpoch + vm.PhaseOffset) % cycleLen;

            if (phase < activeDays)
            {
                var firstSeen = asOf.Date.AddDays(-phase);
                result.Add(MkVm(dev, "rg-nexora-dev", vm.Name, vm.VmSize, vm.Os,
                    baseCpu: 28, nightCpu: 4, availMemMb: 5000,
                    tags: vm.Tags, firstSeen: firstSeen, asOf, seed: vm.Name.GetHashCode()));
            }
            else if (phase < activeDays + deletedDays)
            {
                var firstSeen = asOf.Date.AddDays(-phase);
                var deletedAt = asOf.Date.AddDays(-(phase - activeDays));
                result.Add(MkDeletedVm(dev, "rg-nexora-dev", vm.Name, vm.VmSize, vm.Os,
                    tags: vm.Tags, firstSeen: firstSeen, deletedAt: deletedAt));
            }
            // else: fully absent — omit from results entirely
        }

        return result;
    }

    // ── Daily cost generation ────────────────────────────────────────────────────

    public static IReadOnlyList<ResourceDailyCost> GetDailyCosts(
        IReadOnlyList<AzureResourceBase> resources,
        DateTime asOf,
        Guid runId,
        int daysBack = 30)
    {
        var today = DateOnly.FromDateTime(asOf);
        var costs = new List<ResourceDailyCost>(resources.Count * daysBack);

        foreach (var resource in resources)
        {
            if (!BaseCosts.TryGetValue(resource.Name, out var baseline))
                baseline = 0.10m;

            var isAnomalyTarget = resource.Name == "prod-background-jobs";
            var firstSeenDate   = DateOnly.FromDateTime(resource.FirstSeenAt);
            var deletedDate     = resource.DeletedAt.HasValue
                ? DateOnly.FromDateTime(resource.DeletedAt.Value)
                : (DateOnly?)null;
            var noiseFactor     = FlatCostResources.Contains(resource.Name) ? 0.02 : 0.12;

            for (var d = daysBack - 1; d >= 0; d--)
            {
                var date = today.AddDays(-d);
                if (date < firstSeenDate)                        continue;
                if (deletedDate.HasValue && date > deletedDate)  continue;

                decimal cost;
                if (isAnomalyTarget && d < 7)
                {
                    // Spike: ~10× baseline — reliable High anomaly (900%+ increase)
                    var spike = baseline * 10.33m;
                    cost = spike * (decimal)(1.0 + Noise(resource.ArmResourceId.GetHashCode(), date.DayNumber, 0.08));
                }
                else
                {
                    cost = baseline * (decimal)(1.0 + Noise(resource.ArmResourceId.GetHashCode(), date.DayNumber, noiseFactor));
                }

                costs.Add(new ResourceDailyCost
                {
                    ResourceArmId     = resource.ArmResourceId,
                    Date              = date,
                    Cost              = Math.Max(0m, Math.Round(cost, 4)),
                    Currency          = "USD",
                    LastUpdatedByRunId = runId,
                });
            }
        }

        return costs;
    }

    // ── Metric data point extraction ─────────────────────────────────────────────

    public static IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints(
        IReadOnlyList<AzureResourceBase> resources) =>
        resources
            .OfType<IHasMetrics>()
            .Where(r => r.MetricsCollectedAt.HasValue)
            .SelectMany(r => r.GetMetricDataPoints())
            .ToList();

    /// <summary>
    /// Generates metric data points for every day in the past <paramref name="daysBack"/> days,
    /// producing non-overlapping 24-hour windows that match normal collection cadence.
    /// Each call to <see cref="GetResources"/> is cheap (pure in-memory construction).
    /// </summary>
    public static IReadOnlyList<ResourceMetricDataPoint> GetHistoricalMetricDataPoints(
        Guid orgId, IReadOnlyList<DemoSubscription> subs, DateTime asOf, int daysBack = 30)
    {
        // Rough estimate: 27 resources × avg 5 metrics × 24h × daysBack
        var all = new List<ResourceMetricDataPoint>(daysBack * 27 * 5 * 24);

        for (var d = daysBack - 1; d >= 0; d--)
        {
            // For historical days, pass start-of-next-day so the 24-hour window covers
            // exactly that calendar day (00:00–24:00 UTC). For today, use the current
            // time so the window shows data up to the most recent hour.
            var dayAsOf = d == 0
                ? asOf
                : asOf.Date.AddDays(-d + 1);

            var resources = GetResources(orgId, subs, dayAsOf);
            all.AddRange(GetMetricDataPoints(resources));
        }

        return all;
    }

    // ── Historical run records (for backfill) ────────────────────────────────────

    /// <summary>
    /// Returns one fake completed <see cref="SnapshotRun"/> per <paramref name="intervalHours"/> hours
    /// for every missed slot between <paramref name="fromExclusive"/> and <paramref name="toExclusive"/>.
    /// Used by <c>DemoCollectionService</c> to fill gaps when the scheduler was absent.
    /// </summary>
    public static IReadOnlyList<(SnapshotRun Run, IReadOnlyList<SnapshotRunSubscription> Subscriptions)>
        GetGapFillRuns(
            Guid orgId,
            IReadOnlyList<DemoSubscription> subs,
            int resourceCount,
            int costRowsPerRun,
            int metricPointsPerRun,
            DateTime fromExclusive,
            DateTime toExclusive,
            int intervalHours)
    {
        var result         = new List<(SnapshotRun, IReadOnlyList<SnapshotRunSubscription>)>();
        var subResourceCount = resourceCount / Math.Max(1, subs.Count);
        var subCostCount     = costRowsPerRun / Math.Max(1, subs.Count);
        var subMetricCount   = metricPointsPerRun / Math.Max(1, subs.Count);
        var slot             = fromExclusive.AddHours(intervalHours);

        while (slot < toExclusive)
        {
            var slotIndex  = (int)((slot - fromExclusive).TotalHours / intervalHours);
            var jitter     = TimeSpan.FromMinutes(Noise(orgId.GetHashCode(), slotIndex, 2.0));
            var startedAt  = slot + jitter;
            var duration   = TimeSpan.FromMinutes(2 + Math.Abs(Noise(orgId.GetHashCode(), slotIndex * 31, 2)));
            var completedAt = startedAt + duration;

            var run = new SnapshotRun
            {
                Id                       = Guid.NewGuid(),
                OrganisationId           = orgId,
                StartedAt                = startedAt,
                CompletedAt              = completedAt,
                Status                   = Core.Enums.RunStatus.Completed,
                TriggerSource            = Core.Enums.TriggerSource.Scheduled,
                RunType                  = Core.Enums.RunType.Standard,
                ResourcesCollected       = resourceCount,
                CostRowsCollected        = costRowsPerRun,
                UtilisationRowsCollected = metricPointsPerRun,
            };

            var subRows = subs.Select(sub => new SnapshotRunSubscription
            {
                Id                       = Guid.NewGuid(),
                SnapshotRunId            = run.Id,
                SubscriptionId           = sub.SubscriptionId,
                SubscriptionName         = sub.Name,
                ResourcesCollected       = subResourceCount,
                CostRowsCollected        = subCostCount,
                UtilisationRowsCollected = subMetricCount,
                CompletedAt              = completedAt,
            }).ToList<SnapshotRunSubscription>();

            result.Add((run, subRows));
            slot = slot.AddHours(intervalHours);
        }

        return result;
    }

    /// <summary>
    /// Returns one fake completed <see cref="SnapshotRun"/> per <paramref name="intervalHours"/> hours
    /// going back <paramref name="daysBack"/> days from <paramref name="asOf"/>, each paired with
    /// per-subscription tracking rows. Matches the real scheduler cadence so run history looks authentic.
    /// </summary>
    public static IReadOnlyList<(SnapshotRun Run, IReadOnlyList<SnapshotRunSubscription> Subscriptions)>
        GetHistoricalRuns(
            Guid orgId,
            IReadOnlyList<DemoSubscription> subs,
            int resourceCount,
            int costRowsPerRun,
            int metricPointsPerRun,
            DateTime asOf,
            int daysBack = 180,
            int intervalHours = 6)
    {
        var totalRuns        = daysBack * 24 / intervalHours;
        var result           = new List<(SnapshotRun, IReadOnlyList<SnapshotRunSubscription>)>(totalRuns);
        var subResourceCount = resourceCount / subs.Count;
        var subCostCount     = costRowsPerRun / subs.Count;
        var subMetricCount   = metricPointsPerRun / subs.Count;

        for (var i = totalRuns; i >= 1; i--)
        {
            // Small per-run jitter (±2 min) to avoid perfectly regular timestamps
            var jitterMinutes = Noise(orgId.GetHashCode(), i, 2.0);
            var startedAt     = asOf
                .AddHours(-i * intervalHours)
                .AddMinutes(jitterMinutes);
            var duration      = TimeSpan.FromMinutes(2 + Math.Abs(Noise(orgId.GetHashCode(), i * 31, 2)));
            var completedAt   = startedAt + duration;

            var run = new SnapshotRun
            {
                Id                       = Guid.NewGuid(),
                OrganisationId           = orgId,
                StartedAt                = startedAt,
                CompletedAt              = completedAt,
                Status                   = Core.Enums.RunStatus.Completed,
                TriggerSource            = Core.Enums.TriggerSource.Scheduled,
                RunType                  = Core.Enums.RunType.Standard,
                ResourcesCollected       = resourceCount,
                CostRowsCollected        = costRowsPerRun,
                UtilisationRowsCollected = metricPointsPerRun,
            };

            var subRows = subs.Select(sub => new SnapshotRunSubscription
            {
                Id                       = Guid.NewGuid(),
                SnapshotRunId            = run.Id,
                SubscriptionId           = sub.SubscriptionId,
                SubscriptionName         = sub.Name,
                ResourcesCollected       = subResourceCount,
                CostRowsCollected        = subCostCount,
                UtilisationRowsCollected = subMetricCount,
                CompletedAt              = completedAt,
            }).ToList();

            result.Add((run, subRows));
        }

        return result;
    }

    // ── Cost variability classification ─────────────────────────────────────────
    // Resources billed at a fixed hourly rate get ±2% noise (just billing rounding).
    // Consumption-based or variable resources get ±12% (reflects genuine daily variation).
    private static readonly HashSet<string> FlatCostResources = new(StringComparer.OrdinalIgnoreCase)
    {
        // VMs — fixed hourly rate while running
        "prod-web-01", "prod-web-02", "prod-web-03", "prod-api-01",
        "dev-build-agent", "dev-jumpbox", "dev-perf-test",
        "dev-gpu-experiment", "dev-load-test-01", "dev-load-test-02",
        "dev-analytics-vm", "dev-ml-sandbox", "dev-chaos-agent",
        "dev-sandbox-02", "dev-perf-runner", "dev-legacy-vm",
        // App Service Plans — fixed tier
        "prod-asp", "dev-asp",
        // Redis Cache — fixed tier
        "prod-cache", "dev-cache",
        // SQL Databases — fixed DTU/vCore tier
        "prod-db", "prod-reporting-db", "dev-db", "dev-temp-migration-db",
        // AKS — node-count driven, stable
        "prod-k8s",
        // Recovery vault — flat monthly fee
        "shared-backup-vault",
    };

    // ── Baseline daily costs ─────────────────────────────────────────────────────

    // Baseline daily costs are sized for a realistic ~$11k/month total.
    // rg-nexora-prod-api:  ~$1,850/mo  |  rg-data-platform:    ~$2,280/mo
    // rg-analytics-core:  ~$5,220/mo  |  rg-nexora-dev:        ~$660/mo
    // rg-shared-infra:    ~$945/mo     |  Grand total:          ~$10,955/mo
    private static readonly IReadOnlyDictionary<string, decimal> BaseCosts =
        new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            // rg-nexora-prod-api
            ["prod-web-01"]             = 16.00m,
            ["prod-web-02"]             = 16.00m,
            ["prod-api-01"]             = 13.00m,
            ["prod-asp"]                = 12.00m,
            ["prod-api-app"]            =  1.50m,
            ["prod-background-jobs"]    =  3.00m,   // baseline; spikes to ~$31/day in anomaly window

            // rg-data-platform
            ["prod-db"]                 = 40.00m,
            ["prod-reporting-db"]       = 18.00m,
            ["prod-cache"]              = 15.00m,
            ["prodstoragedata"]         =  2.00m,

            // rg-analytics-core
            ["prod-k8s"]                = 150.00m,
            ["prod-k8s-node-01-disk"]   =   1.50m,
            ["prod-k8s-node-02-disk"]   =   1.50m,
            ["prod-k8s-node-03-disk"]   =   1.50m,
            ["prodstoragebackups"]      =  10.00m,
            ["prod-logs"]               =   8.00m,

            // rg-nexora-dev
            ["dev-build-agent"]         =  6.00m,
            ["dev-jumpbox"]             =  7.00m,
            ["dev-db"]                  =  2.50m,
            ["devstoragedata"]          =  0.50m,
            ["dev-cache"]               =  4.00m,
            ["dev-asp"]                 =  1.50m,
            ["dev-api-app"]             =  0.50m,

            // rg-shared-infra
            ["sharedlogsarchive"]       = 15.00m,
            ["sharedartifacts"]         =  1.50m,
            ["shared-platform-logs"]    = 10.00m,
            ["shared-backup-vault"]     =  5.00m,

            // Orphaned / forgotten resources
            // Unattached managed disks
            ["prod-webapp-data-disk-old"] =  2.55m,   // 1 TB Premium_LRS ~$76/mo
            ["dev-old-disk-01"]           =  0.65m,   // 256 GB Premium_LRS ~$19/mo
            ["dev-old-disk-02"]           =  0.35m,   // 512 GB Standard_LRS ~$10.50/mo
            // Stopped (non-deallocated) VM — compute charges still apply
            ["dev-perf-test"]             = 24.00m,   // Standard_D8s_v3 Windows ~$720/mo
            // Unattached public IPs (static reservation charge)
            ["pip-prod-api-old"]          =  0.10m,
            ["pip-shared-vpn-legacy"]     =  0.10m,
            ["pip-dev-jumpbox-old"]       =  0.10m,
            // Old disk snapshots
            ["snap-prod-db-jan-2024"]     =  0.35m,   // 500 GB ~$10.50/mo
            ["snap-prod-db-jun-2024"]     =  0.35m,
            ["snap-prod-web-nov-2024"]    =  0.09m,   // 128 GB ~$2.70/mo

            // Recently-added active resources
            ["prod-web-03"]              = 16.00m,
            ["dev-staging-api"]          =  0.50m,

            // Soft-deleted resources (historical costs only)
            ["dev-gpu-experiment"]       = 28.00m,   // NC4as_T4_v3 Linux ~$840/mo
            ["dev-temp-migration-db"]    = 12.00m,   // SQL S2 ~$360/mo
            ["dev-load-test-01"]         = 16.00m,   // D4s_v3 Linux ~$480/mo
            ["dev-load-test-02"]         = 16.00m,

            // Cycling rogue VMs (cost varies by VM size)
            ["dev-analytics-vm"]         = 14.00m,
            ["dev-ml-sandbox"]           = 28.00m,   // NC4as_T4_v3 Linux ~$840/mo
            ["dev-chaos-agent"]          =  8.00m,
            ["dev-sandbox-02"]           =  7.00m,
            ["dev-perf-runner"]          = 24.00m,   // D8s_v3 ~$720/mo
            ["dev-legacy-vm"]            =  6.00m,
        };

    // ── Tag constants ────────────────────────────────────────────────────────────
    // Mandatory tag policy keys: Platform (Nexora | Shared Services), Environment
    // (Production | Dev | Test) and Owner. Roughly 90% of active resources comply; the
    // gap constants below deliberately break the policy so compliance reports have targets.

    private const string ProdPlatformTags = """{"Platform":"Nexora","Environment":"Production","Owner":"Priya Raman","CostCenter":"CC-Platform"}""";
    private const string ProdDataTags     = """{"Platform":"Nexora","Environment":"Production","Owner":"Marcus Webb","CostCenter":"CC-Data"}""";
    private const string ProdOpsTags      = """{"Platform":"Nexora","Environment":"Production","Owner":"Elena Kovacs","CostCenter":"CC-Ops"}""";
    private const string DevPlatformTags  = """{"Platform":"Nexora","Environment":"Dev","Owner":"Tom Okafor","CostCenter":"CC-Dev"}""";
    private const string TestPlatformTags = """{"Platform":"Nexora","Environment":"Test","Owner":"Sofia Lindqvist","CostCenter":"CC-Dev"}""";
    private const string SharedOpsTags    = """{"Platform":"Shared Services","Environment":"Production","Owner":"Elena Kovacs","CostCenter":"CC-Ops"}""";
    private const string LoadTestTags     = """{"Platform":"Nexora","Environment":"Test","Owner":"Sofia Lindqvist","Project":"load-test-q2-2025"}""";
    private const string TempDataTags     = """{"Platform":"Nexora","Environment":"Production","Owner":"Marcus Webb","Project":"data-migration-2025"}""";

    // Non-compliant tag sets
    // Rogue / ungoverned resources — none of the mandatory tags
    private const string RogueTags        = """{"Project":"ml-spike"}""";
    // No tags at all
    private const string UntaggedTags     = "{}";
    // Owner key absent
    private const string NoOwnerTags      = """{"Platform":"Nexora","Environment":"Dev","CostCenter":"CC-Dev"}""";
    // Platform absent and Owner present but blank (blank counts as missing)
    private const string LegacyTags       = """{"Environment":"Production","Owner":""}""";

    // Tag sets are written as ARM-style JSON above for readability; parsed to the tag dictionary here.
    private static IReadOnlyDictionary<string, string> ParseTags(string json) =>
        System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? [];

    // ── Resource factory methods ─────────────────────────────────────────────────

    private static VirtualMachineResource MkVm(
        DemoSubscription sub, string rg, string name, string vmSize, string osType,
        double baseCpu, double nightCpu, double availMemMb,
        string tags, DateTime firstSeen, DateTime asOf, int seed,
        DateTime? expiresAt = null, string status = "running")
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.compute/virtualmachines", name);
        var metrics = VmMetrics(armId, asOf, baseCpu, nightCpu, availMemMb, seed);

        var cpuPoints = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints = metrics.Where(m => m.MetricName == "available_memory_mb").ToList();

        return new VirtualMachineResource
        {
            Id                      = Guid.NewGuid(),
            SubscriptionId          = sub.SubscriptionId,
            SubscriptionName        = sub.Name,
            ResourceGroup           = rg,
            ResourceGroupId         = RgId(sub.SubscriptionId, rg),
            Name                    = name,
            ArmResourceType         = "microsoft.compute/virtualmachines",
            ResourceTypeFriendly    = "Virtual Machine",
            ArmResourceId           = armId,
            Location                = "Australia East",
            CollectedTags           = ParseTags(tags),
            FirstSeenAt             = firstSeen,
            ExpiresAt               = expiresAt,
            OsType                  = osType,
            VmSize                  = vmSize,
            Status                  = status,
            CpuPercentAvg           = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95           = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax           = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            AvailableMemoryMbAvg    = Math.Round(memPoints.Average(p => p.Average ?? 0), 0),
            AvailableMemoryMbMin    = Math.Round(memPoints.Min(p => p.Minimum ?? 0), 0),
            DiskReadOpsPerSecAvg    = Math.Round(130.0 + Noise(seed, 7) * 40, 1),
            DiskWriteOpsPerSecAvg   = Math.Round(85.0  + Noise(seed, 11) * 25, 1),
            DiskReadBytesPerSecAvg  = Math.Round((130.0 + Noise(seed, 13) * 40) * 65536, 0),
            DiskWriteBytesPerSecAvg = Math.Round((85.0  + Noise(seed, 17) * 25) * 65536, 0),
            NetworkInMbTotal        = Math.Round(1150  + Noise(seed, 19) * 200, 1),
            NetworkOutMbTotal       = Math.Round(580   + Noise(seed, 23) * 100, 1),
            MetricsCollectedAt      = asOf,
            MetricDataPoints        = metrics,
        };
    }

    private static SqlDatabaseResource MkSql(
        DemoSubscription sub, string rg, string server, string db,
        string edition, string slo, bool isVCore, int maxSizeGb, int skuCapacity,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = SqlArmId(sub.SubscriptionId, rg, server, db);
        var metrics = SqlMetrics(armId, asOf, isVCore, seed);

        var cpuPoints = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var dtuPoints = metrics.Where(m => m.MetricName == "dtu_percent").ToList();
        var storPoints = metrics.Where(m => m.MetricName == "storage_percent").ToList();
        var connPoints = metrics.Where(m => m.MetricName == "connections_successful").ToList();
        var dlockPoints = metrics.Where(m => m.MetricName == "deadlocks").ToList();

        return new SqlDatabaseResource
        {
            Id                          = Guid.NewGuid(),
            SubscriptionId              = sub.SubscriptionId,
            SubscriptionName            = sub.Name,
            ResourceGroup               = rg,
            ResourceGroupId             = RgId(sub.SubscriptionId, rg),
            Name                        = db,
            ArmResourceType             = "microsoft.sql/servers/databases",
            ResourceTypeFriendly        = "SQL Database",
            ArmResourceId               = armId,
            Location                    = "Australia East",
            CollectedTags               = ParseTags(tags),
            FirstSeenAt                 = firstSeen,
            ServerName                  = server,
            Edition                     = edition,
            ServiceObjective            = slo,
            MaxSizeGb                   = maxSizeGb,
            PurchasingModel             = isVCore ? "vCore" : "DTU",
            SkuCapacity                 = skuCapacity,
            CpuPercentAvg               = isVCore ? Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1) : null,
            CpuPercentP95               = isVCore ? Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1) : null,
            CpuPercentMax               = isVCore ? Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1) : null,
            DtuPercentAvg               = isVCore ? null : Math.Round(dtuPoints.Average(p => p.Average ?? 0), 1),
            DtuPercentP95               = isVCore ? null : Math.Round(Percentile95(dtuPoints.Select(p => p.Average ?? 0)), 1),
            DtuPercentMax               = isVCore ? null : Math.Round(dtuPoints.Max(p => p.Maximum ?? 0), 1),
            StoragePercent              = storPoints.Any() ? Math.Round(storPoints.Average(p => p.Average ?? 0), 1) : null,
            ConnectionsSuccessful       = connPoints.Any() ? (long)connPoints.Sum(p => p.Total ?? 0) : null,
            Deadlocks                   = dlockPoints.Any() ? (long)dlockPoints.Sum(p => p.Total ?? 0) : null,
            MetricsCollectedAt          = asOf,
            MetricDataPoints            = metrics,
        };
    }

    private static RedisCacheResource MkRedis(
        DemoSubscription sub, string rg, string name, string sku, string size,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.cache/redis", name);
        var metrics = RedisMetrics(armId, asOf, seed);

        var cpuPoints = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints = metrics.Where(m => m.MetricName == "used_memory_percent").ToList();
        var opsPoints = metrics.Where(m => m.MetricName == "operations_per_sec").ToList();

        return new RedisCacheResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.cache/redis",
            ResourceTypeFriendly = "Azure Cache for Redis",
            ArmResourceId        = armId,
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            Sku                  = sku,
            Size                 = size,
            CpuPercentAvg        = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95        = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax        = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            UsedMemoryPercentAvg = Math.Round(memPoints.Average(p => p.Average ?? 0), 1),
            UsedMemoryPercentP95 = Math.Round(Percentile95(memPoints.Select(p => p.Average ?? 0)), 1),
            UsedMemoryPercentMax = Math.Round(memPoints.Max(p => p.Maximum ?? 0), 1),
            OperationsPerSecAvg  = Math.Round(opsPoints.Average(p => p.Average ?? 0), 1),
            OperationsPerSecP95  = Math.Round(Percentile95(opsPoints.Select(p => p.Average ?? 0)), 1),
            MetricsCollectedAt   = asOf,
            MetricDataPoints     = metrics,
        };
    }

    private static StorageAccountResource MkStorage(
        DemoSubscription sub, string rg, string name,
        string kind, string sku, string accessTier, long usedBytes,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.storage/storageaccounts", name);
        var metrics = StorageMetrics(armId, asOf, usedBytes, seed);

        return new StorageAccountResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.storage/storageaccounts",
            ResourceTypeFriendly = "Storage Account",
            ArmResourceId        = armId,
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            Kind                 = kind,
            SkuName              = sku,
            AccessTier           = accessTier,
            UsedCapacityBytesAvg = usedBytes,
            TransactionsTotal    = Math.Round(1200 + Noise(seed, 3) * 400, 0),
            MetricsCollectedAt   = asOf,
            MetricDataPoints     = metrics,
        };
    }

    private static AppServicePlanResource MkAppPlan(
        DemoSubscription sub, string rg, string name, string tier, string os, int apps,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.web/serverfarms", name);
        var metrics = AppPlanMetrics(armId, asOf, seed);

        var cpuPoints = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints = metrics.Where(m => m.MetricName == "memory_percent").ToList();

        return new AppServicePlanResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.web/serverfarms",
            ResourceTypeFriendly = "App Service Plan",
            ArmResourceId        = armId,
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            Os                   = os,
            PricingTier          = tier,
            NumberOfApps         = apps,
            CpuPercentAvg        = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95        = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax        = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            MemoryPercentAvg     = Math.Round(memPoints.Average(p => p.Average ?? 0), 1),
            MemoryPercentP95     = Math.Round(Percentile95(memPoints.Select(p => p.Average ?? 0)), 1),
            MemoryPercentMax     = Math.Round(memPoints.Max(p => p.Maximum ?? 0), 1),
            DataInMbTotal        = Math.Round(metrics.Where(m => m.MetricName == "data_in_mb").Sum(p => p.Total ?? 0), 1),
            DataOutMbTotal       = Math.Round(metrics.Where(m => m.MetricName == "data_out_mb").Sum(p => p.Total ?? 0), 1),
            MetricsCollectedAt   = asOf,
            MetricDataPoints     = metrics,
        };
    }

    private static AppServiceResource MkAppService(
        DemoSubscription sub, string rg, string name, string planName, string tier,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.web/sites", name);
        var metrics = AppServiceMetrics(armId, asOf, seed);

        var cpuPoints  = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints  = metrics.Where(m => m.MetricName == "memory_working_set_mb").ToList();
        var reqPoints  = metrics.Where(m => m.MetricName == "requests").ToList();
        var respPoints = metrics.Where(m => m.MetricName == "response_time_ms").ToList();

        return new AppServiceResource
        {
            Id                      = Guid.NewGuid(),
            SubscriptionId          = sub.SubscriptionId,
            SubscriptionName        = sub.Name,
            ResourceGroup           = rg,
            ResourceGroupId         = RgId(sub.SubscriptionId, rg),
            Name                    = name,
            ArmResourceType         = "microsoft.web/sites",
            ResourceTypeFriendly    = "App Service",
            ArmResourceId           = armId,
            Location                = "Australia East",
            CollectedTags           = ParseTags(tags),
            FirstSeenAt             = firstSeen,
            AppServicePlanName      = planName,
            PricingTier             = tier,
            CpuPercentAvg           = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95           = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax           = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            MemoryWorkingSetMbAvg   = Math.Round(memPoints.Average(p => p.Average ?? 0), 1),
            MemoryWorkingSetMbP95   = Math.Round(Percentile95(memPoints.Select(p => p.Average ?? 0)), 1),
            MemoryWorkingSetMbMax   = Math.Round(memPoints.Max(p => p.Maximum ?? 0), 1),
            RequestsPerHour         = (long)reqPoints.Average(p => p.Total ?? 0),
            AverageResponseTimeMs   = Math.Round(respPoints.Average(p => p.Average ?? 0), 1),
            MetricsCollectedAt      = asOf,
            MetricDataPoints        = metrics,
        };
    }

    private static FunctionAppResource MkFunctionApp(
        DemoSubscription sub, string rg, string name, string planName,
        bool isAnomalyTarget,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.web/sites", name);
        var metrics = FunctionAppMetrics(armId, asOf, isAnomalyTarget, seed);

        var cpuPoints  = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints  = metrics.Where(m => m.MetricName == "memory_working_set_mb").ToList();
        var exePoints  = metrics.Where(m => m.MetricName == "function_execution_count").ToList();
        var unitPoints = metrics.Where(m => m.MetricName == "function_execution_units").ToList();

        return new FunctionAppResource
        {
            Id                           = Guid.NewGuid(),
            SubscriptionId               = sub.SubscriptionId,
            SubscriptionName             = sub.Name,
            ResourceGroup                = rg,
            ResourceGroupId              = RgId(sub.SubscriptionId, rg),
            Name                         = name,
            ArmResourceType              = "microsoft.web/sites",
            ResourceTypeFriendly         = "App Service",
            ArmResourceId                = armId,
            Location                     = "Australia East",
            CollectedTags                = ParseTags(tags),
            FirstSeenAt                  = firstSeen,
            AppServicePlanName           = planName,
            PricingTier                  = "Consumption (Y1)",
            Kind                         = "functionapp",
            CpuPercentAvg                = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95                = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax                = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            MemoryWorkingSetMbAvg        = Math.Round(memPoints.Average(p => p.Average ?? 0), 1),
            MemoryWorkingSetMbP95        = Math.Round(Percentile95(memPoints.Select(p => p.Average ?? 0)), 1),
            MemoryWorkingSetMbMax        = Math.Round(memPoints.Max(p => p.Maximum ?? 0), 1),
            FunctionExecutionCountTotal  = (long)exePoints.Sum(p => p.Total ?? 0),
            FunctionExecutionUnitsTotal  = Math.Round(unitPoints.Sum(p => p.Total ?? 0), 0),
            MetricsCollectedAt           = asOf,
            MetricDataPoints             = metrics,
        };
    }

    private static AksClusterResource MkAks(
        DemoSubscription sub, string rg, string name, string k8sVersion, string nodeVmSize,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.containerservice/managedclusters", name);
        var metrics = AksMetrics(armId, asOf, seed);

        var cpuPoints = metrics.Where(m => m.MetricName == "cpu_percent").ToList();
        var memPoints = metrics.Where(m => m.MetricName == "memory_rss_percent").ToList();
        var nodePoints = metrics.Where(m => m.MetricName == "node_count").ToList();

        return new AksClusterResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.containerservice/managedclusters",
            ResourceTypeFriendly = "AKS Cluster",
            ArmResourceId        = armId,
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            KubernetesVersion    = k8sVersion,
            ProvisioningState    = "Succeeded",
            NodePoolCount        = 1,
            SystemNodePoolVmSize = nodeVmSize,
            NetworkPlugin        = "azure",
            CpuPercentAvg        = Math.Round(cpuPoints.Average(p => p.Average ?? 0), 1),
            CpuPercentP95        = Math.Round(Percentile95(cpuPoints.Select(p => p.Average ?? 0)), 1),
            CpuPercentMax        = Math.Round(cpuPoints.Max(p => p.Maximum ?? 0), 1),
            MemoryRssPercentAvg  = Math.Round(memPoints.Average(p => p.Average ?? 0), 1),
            MemoryRssPercentP95  = Math.Round(Percentile95(memPoints.Select(p => p.Average ?? 0)), 1),
            MemoryRssPercentMax  = Math.Round(memPoints.Max(p => p.Maximum ?? 0), 1),
            NodeCountAvg         = nodePoints.Any() ? Math.Round(nodePoints.Average(p => p.Average ?? 0), 1) : null,
            NodeCountMax         = nodePoints.Any() ? nodePoints.Max(p => p.Maximum ?? 0) : null,
            MetricsCollectedAt   = asOf,
            MetricDataPoints     = metrics,
        };
    }

    private static ManagedDiskResource MkDisk(
        DemoSubscription sub, string rg, string name, string storageType, int sizeGb,
        string tags, DateTime firstSeen, DateTime asOf, int seed)
    {
        var armId   = ArmId(sub.SubscriptionId, rg, "microsoft.compute/disks", name);
        var metrics = DiskMetrics(armId, asOf, seed);

        var readOps   = metrics.Where(m => m.MetricName == "disk_read_ops_per_sec").ToList();
        var writeOps  = metrics.Where(m => m.MetricName == "disk_write_ops_per_sec").ToList();
        var readBytes = metrics.Where(m => m.MetricName == "disk_read_bytes_per_sec").ToList();
        var writeBytes = metrics.Where(m => m.MetricName == "disk_write_bytes_per_sec").ToList();

        return new ManagedDiskResource
        {
            Id                     = Guid.NewGuid(),
            SubscriptionId         = sub.SubscriptionId,
            SubscriptionName       = sub.Name,
            ResourceGroup          = rg,
            ResourceGroupId        = RgId(sub.SubscriptionId, rg),
            Name                   = name,
            ArmResourceType        = "microsoft.compute/disks",
            ResourceTypeFriendly   = "Managed Disk",
            ArmResourceId          = armId,
            Location               = "Australia East",
            CollectedTags          = ParseTags(tags),
            FirstSeenAt            = firstSeen,
            StorageType            = storageType,
            SizeGb                 = sizeGb,
            DiskState              = "Attached",
            ReadOpsPerSecAvg       = Math.Round(readOps.Average(p => p.Average ?? 0), 1),
            ReadOpsPerSecP95       = Math.Round(Percentile95(readOps.Select(p => p.Average ?? 0)), 1),
            WriteOpsPerSecAvg      = Math.Round(writeOps.Average(p => p.Average ?? 0), 1),
            WriteOpsPerSecP95      = Math.Round(Percentile95(writeOps.Select(p => p.Average ?? 0)), 1),
            ReadBytesPerSecAvg     = Math.Round(readBytes.Average(p => p.Average ?? 0), 0),
            ReadBytesPerSecP95     = Math.Round(Percentile95(readBytes.Select(p => p.Average ?? 0)), 0),
            WriteBytesPerSecAvg    = Math.Round(writeBytes.Average(p => p.Average ?? 0), 0),
            WriteBytesPerSecP95    = Math.Round(Percentile95(writeBytes.Select(p => p.Average ?? 0)), 0),
            MetricsCollectedAt     = asOf,
            MetricDataPoints       = metrics,
        };
    }

    private static ManagedDiskResource MkUnattachedDisk(
        DemoSubscription sub, string rg, string name, string storageType, int sizeGb,
        string tags, DateTime firstSeen, DateTime asOf)
    {
        return new ManagedDiskResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.compute/disks",
            ResourceTypeFriendly = "Managed Disk",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.compute/disks", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            StorageType          = storageType,
            SizeGb               = sizeGb,
            DiskState            = "Unattached",
            MetricDataPoints     = [],
        };
    }

    private static DiskSnapshotResource MkSnapshot(
        DemoSubscription sub, string rg, string name,
        int sizeGb, string storageType, DateTime createdAt,
        string tags, DateTime firstSeen, DateTime asOf)
    {
        return new DiskSnapshotResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.compute/snapshots",
            ResourceTypeFriendly = "Disk Snapshot",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.compute/snapshots", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            SizeGb               = sizeGb,
            StorageType          = storageType,
            CreatedAt            = createdAt,
            IsIncremental        = false,
        };
    }

    private static PublicIpAddressResource MkPublicIp(
        DemoSubscription sub, string rg, string name,
        string tags, DateTime firstSeen, DateTime asOf)
    {
        return new PublicIpAddressResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.network/publicipaddresses",
            ResourceTypeFriendly = "Public IP Address",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.network/publicipaddresses", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            IsAttached           = false,
        };
    }

    private static LogAnalyticsWorkspaceResource MkLogAnalytics(
        DemoSubscription sub, string rg, string name, string sku, int retentionDays,
        string tags, DateTime firstSeen)
    {
        return new LogAnalyticsWorkspaceResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.operationalinsights/workspaces",
            ResourceTypeFriendly = "Log Analytics Workspace",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.operationalinsights/workspaces", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            SkuName              = sku,
            RetentionDays        = retentionDays,
        };
    }

    private static RecoveryServicesVaultResource MkRecoveryVault(
        DemoSubscription sub, string rg, string name, string tags, DateTime firstSeen)
    {
        return new RecoveryServicesVaultResource
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.recoveryservices/vaults",
            ResourceTypeFriendly = "Recovery Services Vault",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.recoveryservices/vaults", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            SkuName              = "Standard",
        };
    }

    private static VirtualMachineResource MkDeletedVm(
        DemoSubscription sub, string rg, string name, string vmSize, string osType,
        string tags, DateTime firstSeen, DateTime deletedAt) =>
        new()
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = name,
            ArmResourceType      = "microsoft.compute/virtualmachines",
            ResourceTypeFriendly = "Virtual Machine",
            ArmResourceId        = ArmId(sub.SubscriptionId, rg, "microsoft.compute/virtualmachines", name),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            DeletedAt            = deletedAt,
            VmSize               = vmSize,
            OsType               = osType,
            Status               = "deallocated",
            MetricDataPoints     = [],
        };

    private static SqlDatabaseResource MkDeletedSql(
        DemoSubscription sub, string rg, string server, string db,
        string edition, string slo, bool isVCore, int maxSizeGb, int skuCapacity,
        string tags, DateTime firstSeen, DateTime deletedAt) =>
        new()
        {
            Id                   = Guid.NewGuid(),
            SubscriptionId       = sub.SubscriptionId,
            SubscriptionName     = sub.Name,
            ResourceGroup        = rg,
            ResourceGroupId      = RgId(sub.SubscriptionId, rg),
            Name                 = db,
            ArmResourceType      = "microsoft.sql/servers/databases",
            ResourceTypeFriendly = "SQL Database",
            ArmResourceId        = SqlArmId(sub.SubscriptionId, rg, server, db),
            Location             = "Australia East",
            CollectedTags        = ParseTags(tags),
            FirstSeenAt          = firstSeen,
            DeletedAt            = deletedAt,
            ServerName           = server,
            Edition              = edition,
            ServiceObjective     = slo,
            MaxSizeGb            = maxSizeGb,
            PurchasingModel      = isVCore ? "vCore" : "DTU",
            SkuCapacity          = skuCapacity,
            MetricDataPoints     = [],
        };

    // ── Metric generators ────────────────────────────────────────────────────────

    private static IReadOnlyList<ResourceMetricDataPoint> VmMetrics(
        string armId, DateTime asOf, double baseCpu, double nightCpu, double availMemMb, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 8);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);
        var totalMemMb = availMemMb * 2.2; // approximate total RAM from available

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var hour  = start.Hour;
            var biz   = hour >= 8 && hour < 20;
            var n1    = Noise(seed, h * 11);
            var n2    = Noise(seed, h * 13);

            var cpu     = Math.Max(1, (biz ? baseCpu : nightCpu) * (1 + n1 * 0.15));
            var cpuMax  = Math.Min(100, cpu * (1.3 + Math.Abs(n2) * 0.25));
            var memAvg  = availMemMb * (1 + n2 * 0.08);
            var memMin  = memAvg * (0.88 + n1 * 0.06);
            var drio    = (biz ? 140.0 : 18.0) * (1 + n1 * 0.2);
            var dwio    = (biz ? 90.0  : 12.0) * (1 + n2 * 0.2);
            var netIn   = (biz ? 165.0 : 22.0) * (1 + n2 * 0.2);
            var netOut  = (biz ? 82.0  : 11.0) * (1 + n1 * 0.2);

            points.Add(Dp(armId, "cpu_percent",            start, end, avg: cpu, max: cpuMax));
            points.Add(Dp(armId, "available_memory_mb",    start, end, avg: memAvg, min: memMin));
            points.Add(Dp(armId, "disk_read_ops_per_sec",  start, end, avg: drio, max: drio * 1.5));
            points.Add(Dp(armId, "disk_write_ops_per_sec", start, end, avg: dwio, max: dwio * 1.5));
            points.Add(Dp(armId, "disk_read_bytes_per_sec",  start, end, avg: drio * 65536, max: drio * 65536 * 1.5));
            points.Add(Dp(armId, "disk_write_bytes_per_sec", start, end, avg: dwio * 65536, max: dwio * 65536 * 1.5));
            points.Add(Dp(armId, "network_in_mb",  start, end, total: netIn));
            points.Add(Dp(armId, "network_out_mb", start, end, total: netOut));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> SqlMetrics(
        string armId, DateTime asOf, bool isVCore, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 5);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);
        var (baseCpu, baseDtu) = isVCore ? (62.0, 0.0) : (0.0, 45.0);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 11);

            var load   = biz ? 1.0 : 0.25;
            var cpu    = Math.Max(1, (isVCore ? baseCpu : baseDtu) * load * (1 + n1 * 0.15));
            var stor   = 38.0 + n2 * 3;
            var conns  = biz ? (long)(480 + n1 * 80) : (long)(40 + n1 * 20);
            var dlocks = biz ? (long)Math.Max(0, 2 + n2 * 2) : 0L;

            if (isVCore)
            {
                points.Add(Dp(armId, "cpu_percent",              start, end, avg: cpu, max: cpu * 1.3));
                points.Add(Dp(armId, "sql_instance_cpu_percent", start, end, avg: cpu * 1.05, max: cpu * 1.4));
                points.Add(Dp(armId, "data_io_percent",          start, end, avg: cpu * 0.65, max: cpu * 0.9));
            }
            else
            {
                points.Add(Dp(armId, "dtu_percent", start, end, avg: cpu, max: cpu * 1.35));
            }

            points.Add(Dp(armId, "storage_percent",        start, end, avg: stor));
            points.Add(Dp(armId, "connections_successful", start, end, total: conns));
            points.Add(Dp(armId, "deadlocks",              start, end, total: dlocks));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> RedisMetrics(
        string armId, DateTime asOf, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 3);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 13);

            var cpu     = Math.Max(1, (biz ? 35.0 : 8.0) * (1 + n1 * 0.15));
            var memUsed = 52.0 + n2 * 4;
            var ops     = (biz ? 2400.0 : 320.0) * (1 + n1 * 0.12);

            points.Add(Dp(armId, "cpu_percent",         start, end, avg: cpu, max: cpu * 1.4));
            points.Add(Dp(armId, "used_memory_percent", start, end, avg: memUsed, max: memUsed + 5, min: memUsed - 3));
            points.Add(Dp(armId, "operations_per_sec",  start, end, avg: ops, max: ops * 1.6));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> AppPlanMetrics(
        string armId, DateTime asOf, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 5);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 11);

            var cpu     = Math.Max(1, (biz ? 40.0 : 6.0) * (1 + n1 * 0.15));
            var mem     = (biz ? 55.0 : 30.0) + n2 * 5;
            var dataIn  = biz ? 220.0 * (1 + n1 * 0.2) : 18.0;
            var dataOut = biz ? 440.0 * (1 + n2 * 0.2) : 36.0;
            var queue   = Math.Max(0, (biz ? 2.5 : 0.0) + n1 * 1.5);

            points.Add(Dp(armId, "cpu_percent",      start, end, avg: cpu, max: cpu * 1.4));
            points.Add(Dp(armId, "memory_percent",   start, end, avg: mem, max: mem + 8, min: mem - 5));
            points.Add(Dp(armId, "data_in_mb",       start, end, total: dataIn));
            points.Add(Dp(armId, "data_out_mb",      start, end, total: dataOut));
            points.Add(Dp(armId, "http_queue_length", start, end, avg: queue, max: queue + Math.Abs(n2) * 3));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> AppServiceMetrics(
        string armId, DateTime asOf, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 4);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 11);

            var cpu    = Math.Max(1, (biz ? 38.0 : 5.0) * (1 + n1 * 0.15));
            var mem    = (biz ? 420.0 : 280.0) + n2 * 30;
            var reqs   = (biz ? 580.0 : 42.0) * (1 + n1 * 0.15);
            var resp   = (biz ? 180.0 : 95.0) + n2 * 20;

            points.Add(Dp(armId, "cpu_percent",          start, end, avg: cpu, max: cpu * 1.5));
            points.Add(Dp(armId, "memory_working_set_mb", start, end, avg: mem, max: mem * 1.15, min: mem * 0.9));
            points.Add(Dp(armId, "requests",             start, end, total: reqs));
            points.Add(Dp(armId, "response_time_ms",     start, end, avg: resp, max: resp * 2.5));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> FunctionAppMetrics(
        string armId, DateTime asOf, bool isAnomalyTarget, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 4);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        // Anomaly target runs hot in the current period (we're in the spike week)
        double baseCpu  = isAnomalyTarget ? 48.0 : 7.0;
        double baseExec = isAnomalyTarget ? 310_000.0 : 28_000.0;
        double baseUnits = isAnomalyTarget ? 1_550_000.0 : 140_000.0;

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 11);

            var load  = biz ? 1.0 : (isAnomalyTarget ? 0.65 : 0.15);
            var cpu   = Math.Max(1, baseCpu * load * (1 + n1 * 0.15));
            var mem   = (biz ? 185.0 : 95.0) * (isAnomalyTarget ? 3.2 : 1.0) * (1 + n2 * 0.1);
            var exec  = baseExec * load * (1 + n1 * 0.12);
            var units = baseUnits * load * (1 + n2 * 0.12);

            points.Add(Dp(armId, "cpu_percent",              start, end, avg: cpu, max: cpu * 1.5));
            points.Add(Dp(armId, "memory_working_set_mb",    start, end, avg: mem, max: mem * 1.2));
            points.Add(Dp(armId, "function_execution_count", start, end, total: exec));
            points.Add(Dp(armId, "function_execution_units", start, end, total: units));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> AksMetrics(
        string armId, DateTime asOf, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 3);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 11);

            var cpu    = Math.Max(5, (biz ? 55.0 : 22.0) * (1 + n1 * 0.12));
            var memRss = (biz ? 63.0 : 45.0) + n2 * 5;
            var nodes  = 3.0; // stable 3-node cluster

            points.Add(Dp(armId, "cpu_percent",      start, end, avg: cpu, max: cpu * 1.35));
            points.Add(Dp(armId, "memory_rss_percent", start, end, avg: memRss, max: memRss + 6, min: memRss - 4));
            points.Add(Dp(armId, "node_count",        start, end, avg: nodes, max: nodes));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> DiskMetrics(
        string armId, DateTime asOf, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 4);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start = windowEnd.AddHours(h - 24);
            var end   = start.AddHours(1);
            var biz   = start.Hour >= 8 && start.Hour < 20;
            var n1    = Noise(seed, h * 7);
            var n2    = Noise(seed, h * 13);

            var readOps  = (biz ? 85.0  : 12.0) * (1 + n1 * 0.2);
            var writeOps = (biz ? 55.0  : 8.0)  * (1 + n2 * 0.2);
            var readBps  = readOps  * 65536;
            var writeBps = writeOps * 65536;

            points.Add(Dp(armId, "disk_read_ops_per_sec",  start, end, avg: readOps, max: readOps * 2.0));
            points.Add(Dp(armId, "disk_write_ops_per_sec", start, end, avg: writeOps, max: writeOps * 2.0));
            points.Add(Dp(armId, "disk_read_bytes_per_sec",  start, end, avg: readBps, max: readBps * 2.0));
            points.Add(Dp(armId, "disk_write_bytes_per_sec", start, end, avg: writeBps, max: writeBps * 2.0));
        }

        return points;
    }

    private static IReadOnlyList<ResourceMetricDataPoint> StorageMetrics(
        string armId, DateTime asOf, long usedBytes, int seed)
    {
        var points = new List<ResourceMetricDataPoint>(24 * 2);
        var windowEnd = new DateTime(asOf.Year, asOf.Month, asOf.Day, asOf.Hour, 0, 0, DateTimeKind.Utc);

        for (var h = 0; h < 24; h++)
        {
            var start  = windowEnd.AddHours(h - 24);
            var end    = start.AddHours(1);
            var biz    = start.Hour >= 8 && start.Hour < 20;
            var n1     = Noise(seed, h * 7);
            var trans  = (biz ? 1400.0 : 180.0) * (1 + n1 * 0.2);

            points.Add(Dp(armId, "used_capacity_bytes", start, end, avg: usedBytes));
            points.Add(Dp(armId, "transactions",        start, end, total: trans));
        }

        return points;
    }

    // ── Utility helpers ──────────────────────────────────────────────────────────

    private static ResourceMetricDataPoint Dp(
        string armId, string metric, DateTime start, DateTime end,
        double? avg = null, double? max = null, double? min = null, double? total = null) =>
        new()
        {
            ResourceArmId = armId,
            MetricName    = metric,
            PeriodStart   = start,
            PeriodEnd     = end,
            Average       = avg   is null ? null : Math.Round(avg.Value, 2),
            Maximum       = max   is null ? null : Math.Round(max.Value, 2),
            Minimum       = min   is null ? null : Math.Round(min.Value, 2),
            Total         = total is null ? null : Math.Round(total.Value, 2),
        };

    private static string DeriveSubId(Guid orgId, int index)
    {
        var bytes = orgId.ToByteArray();
        unchecked
        {
            bytes[0] ^= (byte)(index * 47 + 13);
            bytes[1] ^= (byte)(index * 83 + 29);
            bytes[2] ^= (byte)(index * 61 + 7);
        }
        return new Guid(bytes).ToString("D");
    }

    private static string ArmId(string subId, string rg, string type, string name) =>
        $"/subscriptions/{subId}/resourcegroups/{rg}/providers/{type}/{name}".ToLowerInvariant();

    private static string SqlArmId(string subId, string rg, string server, string db) =>
        $"/subscriptions/{subId}/resourcegroups/{rg}/providers/microsoft.sql/servers/{server}/databases/{db}"
            .ToLowerInvariant();

    private static string RgId(string subId, string rg) =>
        $"/subscriptions/{subId}/resourcegroups/{rg}".ToLowerInvariant();

    private static double Noise(int s1, int s2, double range = 0.1)
    {
        var raw = (uint)HashCode.Combine(s1, s2);
        return (raw / (double)uint.MaxValue * 2 - 1) * range;
    }

    private static double Percentile95(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(v => v).ToArray();
        if (sorted.Length == 0) return 0;
        var i = 0.95 * (sorted.Length - 1);
        var lo = (int)Math.Floor(i);
        var hi = (int)Math.Ceiling(i);
        return lo == hi ? sorted[lo] : sorted[lo] + (i - lo) * (sorted[hi] - sorted[lo]);
    }
}
