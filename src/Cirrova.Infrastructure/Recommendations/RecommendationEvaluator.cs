using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Alerting;
using Cirrova.Core.Models.Resources;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Enrichers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;



namespace Cirrova.Infrastructure.Recommendations;

/// <summary>
/// Evaluates cost-reduction recommendations across all resource types after each
/// snapshot run and persists them to the <c>Recommendations</c> table.
/// </summary>
public class RecommendationEvaluator(
    CirrovaDbContext db,
    IRecommendationRepository repository,
    IResourceMetricDataPointRepository metricRepository,
    IAuditLogger auditLogger,
    IAlertDispatcher alertDispatcher,
    IResourceRepository resourceRepository,
    IAzureRetailPriceService retailPrices,
    ILogger<RecommendationEvaluator> logger) : IRecommendationEvaluator
{
    // Thresholds
    private const double OverProvisionedCpuThreshold     = 20.0;   // % avg CPU — below this a resource may be over-provisioned
    private const double OverProvisionedCpuMaxThreshold  = 80.0;   // % peak CPU — above this, don't flag even if avg is low
    private const double OverProvisionedMemMaxThreshold  = 80.0;   // % peak memory — above this, don't flag (memory pressure rules out over-provisioning)
    private const int    OrphanedSnapshotAgeDays       = 30;
    private const int    MetricsMinimumDays            = 7;      // only flag if we have at least this many days of data
    private const int    RiMinimumRunningDays          = 30;     // resource must have been seen for 30+ days
    private const double RiSavingsRateFallback         = 0.36;   // fallback ~36 % discount used when live pricing is unavailable
    private const int    ImplementedReevaluateDays     = 14;     // re-raise Implemented insights after this many days in case the condition returns

    // Schedule opportunity thresholds
    private const double ScheduleOpportunityIdleThreshold      = 5.0;   // % CPU — below this an hour-slot is considered idle
    private const int    ScheduleOpportunityMinDistinctSlots   = 48;    // minimum distinct (day, hour) slots with ≥ 2 observations
    private const double ScheduleOpportunityMinInactiveFraction = 0.25; // ≥ 25 % of observed slots must be idle to flag
    private const double ScheduleOpportunityMaxInactiveFraction = 0.90; // > 90 % idle → already caught by OverProvisioned

    // Unused resource thresholds
    private const int    UnusedMinimumDataPoints = 24;  // need at least 24 hourly data points (≈ 1 full day) over the 7-day window
    private const double UnusedAksCpuThreshold   = 3.0; // % — below this, assume only system pods are running with no user workloads

    // Projection record used in DetectBusinessHoursInactivityAsync to unify VM and App Service Plan rows
    private sealed record ScheduleCandidate(
        string  ArmResourceId,
        string  Name,
        string  ArmResourceType,
        string? SizeName,
        string  ResourceGroup,
        string  SubscriptionId,
        string  SubscriptionName);

    /// <inheritdoc />
    public async Task EvaluateAsync(IEnumerable<string> subscriptionIds, Guid? organisationId = null, CancellationToken ct = default)
    {
        var subIds = subscriptionIds.ToList();
        if (subIds.Count == 0) return;

        logger.LogInformation(
            "RecommendationEvaluator: evaluating {Count} subscription(s)", subIds.Count);

        var now = DateTime.UtcNow;

        // Build subscription → OrganisationId map for audit logging.
        // A subscription may appear in multiple tenancies; pick first for audit purposes.
        var subRows = await db.AzureSubscriptions
            .AsNoTracking()
            .Where(s => subIds.Contains(s.SubscriptionId))
            .Select(s => new { s.SubscriptionId, s.TenancyId, s.Tenancy.OrganisationId, TenancyName = s.Tenancy.Name })
            .ToListAsync(ct);

        var subToOrgId = subRows
            .GroupBy(s => s.SubscriptionId)
            .ToDictionary(g => g.Key, g => (Guid?)g.First().OrganisationId);

        // For alert dispatch, use only rows belonging to the triggering org so that tenancy name
        // and tenancy ID are correct when a subscription is shared across multiple orgs.
        var orgRows = organisationId.HasValue
            ? subRows.Where(s => s.OrganisationId == organisationId.Value).ToList()
            : subRows;

        var subToTenancyIdForOrg = orgRows
            .GroupBy(s => s.SubscriptionId)
            .ToDictionary(g => g.Key, g => (Guid?)g.First().TenancyId);

        var subToTenancyNameForOrg = orgRows
            .GroupBy(s => s.SubscriptionId)
            .ToDictionary(g => g.Key, g => g.First().TenancyName);

        // Load all existing recommendations (active, snoozed, dismissed) so we can upsert
        // rather than delete-then-reinsert. Keyed by (ResourceArmId, Category).
        var existing = await repository.GetAllForSubscriptionsAsync(subIds, ct);
        var existingLookup = existing
            .GroupBy(r => (r.ResourceArmId, r.Category))
            .ToDictionary(g => g.Key, g => g.First());

        // Run all detectors
        var detected = new List<Recommendation>();
        detected.AddRange(await DetectOrphanedDisksAsync(subIds, now, ct));
        detected.AddRange(await DetectUnattachedPublicIpsAsync(subIds, now, ct));
        detected.AddRange(await DetectOldSnapshotsAsync(subIds, now, ct));
        detected.AddRange(await DetectStoppedVmsAsync(subIds, now, ct));
        detected.AddRange(await DetectOverProvisionedVmsAsync(subIds, now, ct));
        detected.AddRange(await DetectOverProvisionedAppServicePlansAsync(subIds, now, ct));
        detected.AddRange(await DetectEmptyAppServicePlansAsync(subIds, now, ct));
        detected.AddRange(await DetectOverProvisionedSqlDatabasesAsync(subIds, now, ct));
        detected.AddRange(await DetectReservedInstanceOpportunitiesAsync(subIds, now, ct));
        detected.AddRange(await DetectBusinessHoursInactivityAsync(subIds, now, ct));
        detected.AddRange(await DetectUnusedResourcesAsync(subIds, now, ct));
        detected.AddRange(await DetectHybridBenefitOpportunitiesAsync(subIds, now, ct));
        detected.AddRange(await DetectExpiredResourcesAsync(subIds, now, ct));

        // Track which (ResourceArmId, Category) pairs were detected this run
        var detectedKeys = new HashSet<(string, RecommendationCategory)>();

        var toInsert = new List<Recommendation>();
        var toUpdate = new List<Recommendation>();

        foreach (var rec in detected)
        {
            var key = (rec.ResourceArmId, rec.Category);
            detectedKeys.Add(key);

            if (!existingLookup.TryGetValue(key, out var prior))
            {
                // No existing record — insert fresh
                toInsert.Add(rec);
                continue;
            }

            // A dismissed record exists for this (resource, category).
            // Rules:
            //  • FalsePositive / NotRelevant / AcceptedRisk → permanent user decision, never re-raise.
            //  • Implemented → re-raise after ImplementedReevaluateDays in case the condition returns.
            //  • AutoResolved → system action, always allow re-raise when the condition re-appears.
            if (prior.DismissedAt.HasValue && prior.ActionTaken != RecommendationActionType.AutoResolved)
            {
                var canReraise = prior.ActionTaken == RecommendationActionType.Implemented
                              && prior.DismissedAt.Value < now.AddDays(-ImplementedReevaluateDays);
                if (!canReraise) continue;
            }

            // Active, snoozed, or previously dismissed (auto-resolved / implemented past cooling-off):
            // update in-place with current metrics so the data stays fresh without losing the record
            // identity or snooze state.
            prior.Detail                 = rec.Detail;
            prior.Severity               = rec.Severity;
            prior.EstimatedMonthlySaving = rec.EstimatedMonthlySaving;
            prior.Currency               = rec.Currency;
            prior.DetectedAt             = now;

            // Re-open any previously-closed record now that the condition has re-appeared.
            if (prior.DismissedAt.HasValue)
            {
                prior.DismissedAt  = null;
                prior.ActionTaken  = null;
                prior.SnoozedUntil = null;
            }

            toUpdate.Add(prior);
        }

        // Self-cancel: any active or snoozed recommendation whose condition is gone
        var staleIds = existing
            .Where(r => !r.DismissedAt.HasValue                                   // not already dismissed
                     && !detectedKeys.Contains((r.ResourceArmId, r.Category)))    // condition no longer present
            .Select(r => r.Id)
            .ToList();

        await repository.BulkInsertAsync(toInsert, ct);
        await repository.BulkUpdateAsync(toUpdate, ct);
        await repository.AutoCancelStaleAsync(staleIds, ct);

        // Resource tags feed alert rules scoped by TagFilters; without them those rules never match.
        var armToTags = toInsert.Count > 0
            ? await resourceRepository.GetTagsByArmIdsAsync(toInsert.Select(r => r.ResourceArmId), ct)
            : new Dictionary<string, Dictionary<string, string>>();

        foreach (var r in toInsert)
        {
            var orgId = subToOrgId.GetValueOrDefault(r.SubscriptionId);
            auditLogger.InsightRaised(r.Id, r.ResourceName, r.Category.ToString(), orgId);

            var dispatchOrgId = organisationId ?? orgId;
            if (!dispatchOrgId.HasValue) continue;

            var tenancyId   = subToTenancyIdForOrg.GetValueOrDefault(r.SubscriptionId);
            var tenancyName = subToTenancyNameForOrg.GetValueOrDefault(r.SubscriptionId, string.Empty);
            try
            {
                await alertDispatcher.DispatchAsync(new AlertEvent
                {
                    OrganisationId    = dispatchOrgId.Value,
                    EventType         = AlertEventType.InsightRaised,
                    EntityId          = r.Id.ToString(),
                    EntityStateKey    = r.Category.ToString(),
                    TenancyId         = tenancyId,
                    SubscriptionId    = r.SubscriptionId,
                    ResourceGroupName = r.ResourceGroup,
                    Tags              = armToTags.GetValueOrDefault(r.ResourceArmId),
                    Payload           = new
                    {
                        insightId             = r.Id,
                        resourceName           = r.ResourceName,
                        resourceType           = r.ResourceType,
                        resourceGroup          = r.ResourceGroup,
                        subscriptionId         = r.SubscriptionId,
                        subscriptionName       = r.SubscriptionName,
                        tenancyName,
                        category               = r.Category.ToString(),
                        severity               = r.Severity.ToString(),
                        estimatedMonthlySaving = r.EstimatedMonthlySaving,
                        currency               = r.Currency,
                        detail                 = r.Detail,
                        detectedAt             = r.DetectedAt.ToString("dd MMM yyyy HH:mm UTC"),
                    },
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Failed to dispatch InsightRaised alert for recommendation {Id}", r.Id);
            }
        }

        logger.LogInformation(
            "RecommendationEvaluator: {Insert} inserted, {Update} updated, {Cancel} auto-cancelled " +
            "for {SubCount} subscription(s)",
            toInsert.Count, toUpdate.Count, staleIds.Count, subIds.Count);
    }

    // -----------------------------------------------------------------------
    // Detection methods
    // -----------------------------------------------------------------------

    /// <summary>Managed disks that are not attached to any VM.</summary>
    private async Task<IEnumerable<Recommendation>> DetectOrphanedDisksAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));

        var disks = await db.ManagedDisks
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.DiskState != null
                     && d.DiskState != "Attached")
            .ToListAsync(ct);

        if (disks.Count == 0) return [];

        var armIds = disks.Select(d => d.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return disks.Select(d =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(d.ArmResourceId);
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = d.ArmResourceId,
                ResourceName           = d.Name,
                ResourceType           = d.ArmResourceType,
                ResourceGroup          = d.ResourceGroup,
                SubscriptionId         = d.SubscriptionId,
                SubscriptionName       = d.SubscriptionName,
                Category               = RecommendationCategory.OrphanedResource,
                Severity               = cost > 10m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"Managed disk '{d.Name}' is in state '{d.DiskState}' and is not attached to any virtual machine. " +
                                         $"Unattached disks continue to accrue storage charges. Consider deleting or archiving this disk.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>Public IP addresses not associated with a NIC or load balancer.</summary>
    private async Task<IEnumerable<Recommendation>> DetectUnattachedPublicIpsAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));

        var ips = await db.PublicIpAddresses
            .Where(p => subIds.Contains(p.SubscriptionId) && p.DeletedAt == null && p.IsAttached == false)
            .ToListAsync(ct);

        if (ips.Count == 0) return [];

        var armIds = ips.Select(p => p.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return ips.Select(p =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(p.ArmResourceId);
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = p.ArmResourceId,
                ResourceName           = p.Name,
                ResourceType           = p.ArmResourceType,
                ResourceGroup          = p.ResourceGroup,
                SubscriptionId         = p.SubscriptionId,
                SubscriptionName       = p.SubscriptionName,
                Category               = RecommendationCategory.OrphanedResource,
                Severity               = RecommendationSeverity.Low,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"Public IP address '{p.Name}' ({p.IpAddress ?? "no IP"}) is not associated with any NIC or load balancer. " +
                                         $"Idle public IPs still incur charges. Delete it if it is no longer needed.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>Disk snapshots older than 30 days.</summary>
    private async Task<IEnumerable<Recommendation>> DetectOldSnapshotsAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff      = DateOnly.FromDateTime(now.AddDays(-30));
        var ageCutoff   = now.AddDays(-OrphanedSnapshotAgeDays);

        var snapshots = await db.DiskSnapshots
            .Where(s => subIds.Contains(s.SubscriptionId)
                     && s.DeletedAt == null
                     && s.CreatedAt.HasValue
                     && s.CreatedAt.Value < ageCutoff)
            .ToListAsync(ct);

        if (snapshots.Count == 0) return [];

        var armIds = snapshots.Select(s => s.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return snapshots.Select(s =>
        {
            var ageDays = (int)(now - s.CreatedAt!.Value).TotalDays;
            var (cost, currency) = costLookup.GetValueOrDefault(s.ArmResourceId);
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = s.ArmResourceId,
                ResourceName           = s.Name,
                ResourceType           = s.ArmResourceType,
                ResourceGroup          = s.ResourceGroup,
                SubscriptionId         = s.SubscriptionId,
                SubscriptionName       = s.SubscriptionName,
                Category               = RecommendationCategory.OrphanedResource,
                Severity               = ageDays > 90 ? RecommendationSeverity.Medium : RecommendationSeverity.Low,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"Disk snapshot '{s.Name}' is {ageDays} days old" +
                                         (s.SizeGb.HasValue ? $" ({s.SizeGb} GiB)" : string.Empty) +
                                         ". Old snapshots accumulate storage costs over time. Review whether this snapshot is still required.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>VMs in Stopped (non-deallocated) state — still incurring compute charges.</summary>
    private async Task<IEnumerable<Recommendation>> DetectStoppedVmsAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));

        // "VM stopped" = OS-level shutdown, compute charges still apply.
        // "VM deallocated" = no compute charges.
        var vms = await db.VirtualMachines
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.Status != null
                     && v.Status.ToLower().Contains("stopped")
                     && !v.Status.ToLower().Contains("deallocated"))
            .ToListAsync(ct);

        if (vms.Count == 0) return [];

        var armIds = vms.Select(v => v.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return vms.Select(v =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(v.ArmResourceId);
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = v.ArmResourceId,
                ResourceName           = v.Name,
                ResourceType           = v.ArmResourceType,
                ResourceGroup          = v.ResourceGroup,
                SubscriptionId         = v.SubscriptionId,
                SubscriptionName       = v.SubscriptionName,
                Category               = RecommendationCategory.StoppedVm,
                Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"Virtual machine '{v.Name}' ({v.VmSize ?? "unknown size"}) is in state '{v.Status}'. " +
                                         $"A stopped (non-deallocated) VM continues to accrue compute charges. " +
                                         $"Deallocate the VM to stop charges, or delete it if it is no longer needed.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>VMs with average CPU below the over-provisioning threshold.</summary>
    private async Task<IEnumerable<Recommendation>> DetectOverProvisionedVmsAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));
        var metricsCutoff = now.AddDays(-MetricsMinimumDays);

        // A VM is only considered over-provisioned if average CPU is low AND the CPU
        // peak is also low — burst saturation rules out right-sizing.
        var vms = await db.VirtualMachines
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.CpuPercentAvg.HasValue
                     && v.CpuPercentAvg.Value < OverProvisionedCpuThreshold
                     && (v.CpuPercentMax == null || v.CpuPercentMax.Value < OverProvisionedCpuMaxThreshold)
                     && v.MetricsCollectedAt.HasValue
                     && v.MetricsCollectedAt.Value >= metricsCutoff
                     && (v.Status == null || !v.Status.ToLower().Contains("deallocated")))
            .ToListAsync(ct);

        if (vms.Count == 0) return [];

        // Sanity check: skip VMs where no smaller SKU tier exists (e.g. already at 1 vCPU).
        vms = vms.Where(v => VmHasSmallerTier(v.VmSize)).ToList();
        if (vms.Count == 0) return [];

        var armIds = vms.Select(v => v.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return vms.Select(v =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(v.ArmResourceId);
            // Estimate: right-sizing to next smaller SKU typically saves 40–50% of compute cost
            var estimatedSaving = cost > 0m ? Math.Round(cost * 0.45m, 2) : (decimal?)null;
            // Memory is reported as available MB (not %), so include it as context in the detail only
            var memPart = v.AvailableMemoryMbAvg.HasValue
                ? $" Available memory averaged {v.AvailableMemoryMbAvg:F0} MB."
                : string.Empty;
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = v.ArmResourceId,
                ResourceName           = v.Name,
                ResourceType           = v.ArmResourceType,
                ResourceGroup          = v.ResourceGroup,
                SubscriptionId         = v.SubscriptionId,
                SubscriptionName       = v.SubscriptionName,
                Category               = RecommendationCategory.OverProvisioned,
                Severity               = v.CpuPercentAvg < 5 ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = estimatedSaving,
                Currency               = currency,
                Detail                 = $"Virtual machine '{v.Name}' ({v.VmSize ?? "unknown size"}) has averaged only " +
                                         $"{v.CpuPercentAvg:F1}% CPU utilisation (peak {v.CpuPercentMax:F1}%).{memPart} " +
                                         $"Consider right-sizing to a smaller SKU to reduce cost.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>App Service Plans with average CPU below the over-provisioning threshold.</summary>
    private async Task<IEnumerable<Recommendation>> DetectOverProvisionedAppServicePlansAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));
        var metricsCutoff = now.AddDays(-MetricsMinimumDays);

        // A plan is only considered over-provisioned if average CPU is low AND neither
        // CPU peak nor memory peak is high — peak pressure rules out right-sizing.
        var plans = await db.AppServicePlans
            .Where(p => subIds.Contains(p.SubscriptionId)
                     && p.DeletedAt == null
                     && p.CpuPercentAvg.HasValue
                     && p.CpuPercentAvg.Value < OverProvisionedCpuThreshold
                     && (p.CpuPercentMax == null || p.CpuPercentMax.Value < OverProvisionedCpuMaxThreshold)
                     && (p.MemoryPercentMax == null || p.MemoryPercentMax.Value < OverProvisionedMemMaxThreshold)
                     && p.MetricsCollectedAt.HasValue
                     && p.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (plans.Count == 0) return [];

        // Sanity check: skip plans already at the floor of their tier family (e.g. B1, S1, P1v2).
        plans = plans.Where(p => AspHasSmallerTier(p.PricingTier)).ToList();
        if (plans.Count == 0) return [];

        var armIds = plans.Select(p => p.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return plans.Select(p =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(p.ArmResourceId);
            var estimatedSaving = cost > 0m ? Math.Round(cost * 0.45m, 2) : (decimal?)null;
            var memPart = p.MemoryPercentAvg.HasValue
                ? $" Memory averaged {p.MemoryPercentAvg:F1}%."
                : string.Empty;
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = p.ArmResourceId,
                ResourceName           = p.Name,
                ResourceType           = p.ArmResourceType,
                ResourceGroup          = p.ResourceGroup,
                SubscriptionId         = p.SubscriptionId,
                SubscriptionName       = p.SubscriptionName,
                Category               = RecommendationCategory.OverProvisioned,
                Severity               = p.CpuPercentAvg < 5 ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = estimatedSaving,
                Currency               = currency,
                Detail                 = $"App Service Plan '{p.Name}' ({p.PricingTier ?? "unknown tier"}) has averaged only " +
                                         $"{p.CpuPercentAvg:F1}% CPU utilisation (peak {p.CpuPercentMax:F1}%).{memPart} " +
                                         $"Consider scaling down to a lower pricing tier to reduce cost.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>App Service Plans with no hosted apps or function apps, on a paid tier.</summary>
    private async Task<IEnumerable<Recommendation>> DetectEmptyAppServicePlansAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));

        var plans = await db.AppServicePlans
            .Where(p => subIds.Contains(p.SubscriptionId)
                     && p.DeletedAt == null
                     && p.NumberOfApps.HasValue
                     && p.NumberOfApps == 0
                     && p.PricingTier != null
                     && !p.PricingTier.StartsWith("Free")
                     && !p.PricingTier.StartsWith("Shared")
                     && !p.PricingTier.StartsWith("Dynamic"))
            .ToListAsync(ct);

        if (plans.Count == 0) return [];

        var armIds     = plans.Select(p => p.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return plans.Select(p =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(p.ArmResourceId);

            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = p.ArmResourceId,
                ResourceName           = p.Name,
                ResourceType           = p.ArmResourceType,
                ResourceGroup          = p.ResourceGroup,
                SubscriptionId         = p.SubscriptionId,
                SubscriptionName       = p.SubscriptionName,
                Category               = RecommendationCategory.OrphanedResource,
                Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"App Service Plan '{p.Name}' ({p.PricingTier ?? "unknown tier"}) has no hosted " +
                                         $"apps or function apps. The plan is incurring charges with no active workloads. " +
                                         $"Consider deleting it or deploying apps to it.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>SQL Databases with consistently low DTU or vCore CPU utilisation.</summary>
    private async Task<IEnumerable<Recommendation>> DetectOverProvisionedSqlDatabasesAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff        = DateOnly.FromDateTime(now.AddDays(-30));
        var metricsCutoff = now.AddDays(-MetricsMinimumDays);

        // DTU-based: flag if average DTU is low AND peak DTU is also low — DTU is a composite
        // of CPU, memory, and I/O, so a high peak rules out right-sizing.
        var dtuDbs = await db.SqlDatabases
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.PurchasingModel == "DTU"
                     && d.DtuPercentAvg.HasValue
                     && d.DtuPercentAvg.Value < OverProvisionedCpuThreshold
                     && (d.DtuPercentMax == null || d.DtuPercentMax.Value < OverProvisionedCpuMaxThreshold)
                     && d.MetricsCollectedAt.HasValue
                     && d.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        // vCore-based provisioned only (serverless has MinVCores set and auto-scales, so skip it).
        // Guard on both CPU peak and data IO peak — high IO pressure also rules out right-sizing.
        var vcoreDbs = await db.SqlDatabases
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.PurchasingModel != "DTU"
                     && d.MinVCores == null
                     && d.CpuPercentAvg.HasValue
                     && d.CpuPercentAvg.Value < OverProvisionedCpuThreshold
                     && (d.CpuPercentMax == null || d.CpuPercentMax.Value < OverProvisionedCpuMaxThreshold)
                     && (d.DataIoPercentMax == null || d.DataIoPercentMax.Value < OverProvisionedCpuMaxThreshold)
                     && d.MetricsCollectedAt.HasValue
                     && d.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        var all = dtuDbs.Concat(vcoreDbs).ToList();
        if (all.Count == 0) return [];

        // Sanity check: skip databases already at the minimum tier for their purchasing model.
        // DTU: Basic = 5 DTUs is the absolute floor.
        // vCore: 2 vCores is the smallest General Purpose allocation.
        all = all.Where(d => SqlDbHasSmallerTier(d.PurchasingModel, d.SkuCapacity)).ToList();
        if (all.Count == 0) return [];

        var armIds    = all.Select(d => d.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return all.Select(d =>
        {
            var (cost, currency) = costLookup.GetValueOrDefault(d.ArmResourceId);
            var estimatedSaving  = cost > 0m ? Math.Round(cost * 0.45m, 2) : (decimal?)null;
            var isDtu            = d.PurchasingModel == "DTU";
            var utilPercent      = isDtu ? d.DtuPercentAvg : d.CpuPercentAvg;
            var metricLabel      = isDtu ? "DTU" : "vCore CPU";
            var skuDescription   = isDtu
                ? $"{d.Edition} {d.ServiceObjective} ({d.SkuCapacity?.ToString() ?? "?"} DTUs)"
                : $"{d.Edition} {d.ServiceObjective} ({d.SkuCapacity?.ToString() ?? "?"} vCores)";

            var peakPercent = isDtu ? d.DtuPercentMax : d.CpuPercentMax;
            var ioSuffix    = !isDtu && d.DataIoPercentAvg.HasValue
                ? $" Data IO averaged {d.DataIoPercentAvg:F1}%."
                : string.Empty;
            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = d.ArmResourceId,
                ResourceName           = d.Name,
                ResourceType           = d.ArmResourceType,
                ResourceGroup          = d.ResourceGroup,
                SubscriptionId         = d.SubscriptionId,
                SubscriptionName       = d.SubscriptionName,
                Category               = RecommendationCategory.OverProvisioned,
                Severity               = utilPercent < 5 ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = estimatedSaving,
                Currency               = currency,
                Detail                 = $"SQL Database '{d.Name}' on server '{d.ServerName ?? "unknown"}' " +
                                         $"({skuDescription}) has averaged only {utilPercent:F1}% {metricLabel} utilisation " +
                                         $"(peak {peakPercent:F1}%).{ioSuffix} " +
                                         $"Consider scaling down to a lower service tier or fewer {(isDtu ? "DTUs" : "vCores")} to reduce cost.",
                DetectedAt             = now,
            };
        });
    }

    /// <summary>
    /// Resources that have run continuously for 30+ days with a stable SKU —
    /// good candidates for Reserved Instance or Reserved Capacity pricing.
    /// Covers VMs, VM Scale Sets, SQL Databases (vCore), Kusto clusters, and Redis Caches.
    /// </summary>
    private async Task<IEnumerable<Recommendation>> DetectReservedInstanceOpportunitiesAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var costCutoff = DateOnly.FromDateTime(now.AddDays(-30));
        var riCutoff   = now.AddDays(-RiMinimumRunningDays);
        var results    = new List<Recommendation>();

        // --- Virtual Machines ---
        var vms = await db.VirtualMachines
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.FirstSeenAt != default
                     && v.FirstSeenAt < riCutoff
                     && v.VmSize != null
                     && v.Status != null
                     && v.Status.ToLower().Contains("running"))
            .ToListAsync(ct);

        if (vms.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(vms.Select(v => v.ArmResourceId).ToList(), costCutoff, ct);
            foreach (var v in vms)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(v.ArmResourceId);
                if (cost <= 0m) continue;
                var liveRate = await retailPrices.GetReservedInstanceSavingsRateAsync(v.VmSize!, v.Location, ct);
                results.Add(BuildRiRecommendation(v, now, $"Virtual machine '{v.Name}' ({v.VmSize})",
                    cost, currency, liveRate, "Reserved Instance or Azure Savings Plan"));
            }
        }

        // --- Virtual Machine Scale Sets ---
        var vmssList = await db.VirtualMachineScaleSets
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.FirstSeenAt != default
                     && v.FirstSeenAt < riCutoff
                     && v.SkuName != null)
            .ToListAsync(ct);

        if (vmssList.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(vmssList.Select(v => v.ArmResourceId).ToList(), costCutoff, ct);
            foreach (var v in vmssList)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(v.ArmResourceId);
                if (cost <= 0m) continue;
                var liveRate = await retailPrices.GetReservedInstanceSavingsRateAsync(v.SkuName!, v.Location, ct);
                results.Add(BuildRiRecommendation(v, now, $"VM Scale Set '{v.Name}' ({v.SkuName})",
                    cost, currency, liveRate, "Reserved Instance or Azure Savings Plan"));
            }
        }

        // --- SQL Databases (vCore only; exclude master and serverless auto-scale) ---
        var sqlDbs = await db.SqlDatabases
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.FirstSeenAt != default
                     && d.FirstSeenAt < riCutoff
                     && d.PurchasingModel != "DTU"
                     && d.MinVCores == null      // exclude serverless (auto-scales, not fixed commitment)
                     && d.ServiceObjective != null
                     && d.Name != "master")
            .ToListAsync(ct);

        if (sqlDbs.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(sqlDbs.Select(d => d.ArmResourceId).ToList(), costCutoff, ct);
            foreach (var d in sqlDbs)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(d.ArmResourceId);
                if (cost <= 0m) continue;
                var liveRate = await retailPrices.GetReservedInstanceSavingsRateForServiceAsync(
                    d.ServiceObjective!, d.Location, "SQL Database", ct);
                results.Add(BuildRiRecommendation(d, now,
                    $"SQL Database '{d.Name}' on '{d.ServerName ?? "unknown"}' ({d.Edition} {d.ServiceObjective})",
                    cost, currency, liveRate, "SQL Reserved Capacity"));
            }
        }

        // --- Kusto (Azure Data Explorer) clusters ---
        var kustoClusters = await db.KustoClusters
            .Where(k => subIds.Contains(k.SubscriptionId)
                     && k.DeletedAt == null
                     && k.FirstSeenAt != default
                     && k.FirstSeenAt < riCutoff
                     && k.Sku != null
                     && k.State != null && k.State.ToLower() == "running")
            .ToListAsync(ct);

        if (kustoClusters.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(kustoClusters.Select(k => k.ArmResourceId).ToList(), costCutoff, ct);
            foreach (var k in kustoClusters)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(k.ArmResourceId);
                if (cost <= 0m) continue;
                var liveRate = await retailPrices.GetReservedInstanceSavingsRateForServiceAsync(
                    k.Sku!, k.Location, "Azure Data Explorer", ct);
                results.Add(BuildRiRecommendation(k, now, $"Kusto cluster '{k.Name}' ({k.Sku})",
                    cost, currency, liveRate, "Azure Data Explorer Reserved Capacity"));
            }
        }

        // --- Redis Caches ---
        // armSkuName convention for Redis in the Retail Prices API: "{Sku}_{Size}" e.g. "Standard_C1".
        var redisCaches = await db.RedisCaches
            .Where(r => subIds.Contains(r.SubscriptionId)
                     && r.DeletedAt == null
                     && r.FirstSeenAt != default
                     && r.FirstSeenAt < riCutoff
                     && r.Sku != null
                     && r.Size != null)
            .ToListAsync(ct);

        if (redisCaches.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(redisCaches.Select(r => r.ArmResourceId).ToList(), costCutoff, ct);
            foreach (var r in redisCaches)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(r.ArmResourceId);
                if (cost <= 0m) continue;
                var armSkuName = $"{r.Sku}_{r.Size}";
                var liveRate   = await retailPrices.GetReservedInstanceSavingsRateForServiceAsync(
                    armSkuName, r.Location, "Azure Cache for Redis", ct);
                results.Add(BuildRiRecommendation(r, now, $"Redis Cache '{r.Name}' ({r.Sku} {r.Size})",
                    cost, currency, liveRate, "Redis Reserved Capacity"));
            }
        }

        return results;
    }

    private Recommendation BuildRiRecommendation(
        AzureResourceBase r, DateTime now, string resourceDescription,
        decimal cost, string? currency, double? liveRate, string commitmentLabel)
    {
        var savingsRate   = liveRate ?? RiSavingsRateFallback;
        var rateSource    = liveRate.HasValue ? "live pricing" : "estimated";
        var monthlySaving = Math.Round(cost * (decimal)savingsRate, 2);
        var annualSaving  = Math.Round(monthlySaving * 12m, 2);
        var runningDays   = r.FirstSeenAt == default
            ? RiMinimumRunningDays
            : Math.Max(RiMinimumRunningDays, (int)(now - r.FirstSeenAt).TotalDays);

        return new Recommendation
        {
            Id                     = Guid.NewGuid(),
            ResourceArmId          = r.ArmResourceId,
            ResourceName           = r.Name,
            ResourceType           = r.ArmResourceType,
            ResourceGroup          = r.ResourceGroup,
            SubscriptionId         = r.SubscriptionId,
            SubscriptionName       = r.SubscriptionName,
            Category               = RecommendationCategory.ReservedInstanceOpportunity,
            Severity               = monthlySaving > 100m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
            EstimatedMonthlySaving = monthlySaving,
            Currency               = currency,
            Detail                 = $"{resourceDescription} has been running continuously for {runningDays}+ days " +
                                     $"with a stable SKU. A 1-year {commitmentLabel} could save approximately " +
                                     $"{currency} {monthlySaving:N2}/month ({currency} {annualSaving:N2}/year) " +
                                     $"— a {savingsRate:P0} discount based on {rateSource}.",
            DetectedAt             = now,
        };
    }

    /// <summary>
    /// Resources (VMs and App Service Plans) whose hourly CPU metrics reveal a clear
    /// business-hours-only pattern — consistently idle outside a regular active window
    /// and/or on weekends — making them good candidates for scheduled start/stop cycles.
    /// </summary>
    private async Task<IEnumerable<Recommendation>> DetectBusinessHoursInactivityAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var metricsCutoff      = now.AddDays(-MetricsMinimumDays);
        var metricsWindowStart = now.AddDays(-28);

        // Running VMs with recently-collected metrics
        var vmRows = await db.VirtualMachines
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.MetricsCollectedAt.HasValue
                     && v.MetricsCollectedAt.Value >= metricsCutoff
                     && (v.Status == null || !v.Status.ToLower().Contains("deallocated")))
            .Select(v => new
            {
                v.ArmResourceId, v.Name, v.ArmResourceType,
                v.ResourceGroup, v.SubscriptionId, v.SubscriptionName,
                SizeName = v.VmSize,
            })
            .ToListAsync(ct);

        // App Service Plans with recently-collected metrics
        var planRows = await db.AppServicePlans
            .Where(p => subIds.Contains(p.SubscriptionId)
                     && p.DeletedAt == null
                     && p.MetricsCollectedAt.HasValue
                     && p.MetricsCollectedAt.Value >= metricsCutoff)
            .Select(p => new
            {
                p.ArmResourceId, p.Name, p.ArmResourceType,
                p.ResourceGroup, p.SubscriptionId, p.SubscriptionName,
                SizeName = p.PricingTier,
            })
            .ToListAsync(ct);

        var candidates = vmRows
            .Select(r => new ScheduleCandidate(r.ArmResourceId, r.Name, r.ArmResourceType, r.SizeName, r.ResourceGroup, r.SubscriptionId, r.SubscriptionName))
            .Concat(planRows.Select(r => new ScheduleCandidate(r.ArmResourceId, r.Name, r.ArmResourceType, r.SizeName, r.ResourceGroup, r.SubscriptionId, r.SubscriptionName)))
            .ToList();

        if (candidates.Count == 0) return [];

        var candidateIndex = candidates.ToDictionary(c => c.ArmResourceId);
        var allArmIds      = candidates.Select(c => c.ArmResourceId).ToList();

        // Load cpu_percent hourly data points for the last 28 days
        var rawPoints = await metricRepository.GetSeriesForResourcesAsync(allArmIds, "cpu_percent", metricsWindowStart, ct);

        if (rawPoints.Count == 0) return [];

        // Group: resource → (DayOfWeek int, HourOfDay int) → list of observed CPU averages
        var metricsByResource = rawPoints
            .GroupBy(p => p.ResourceArmId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .GroupBy(p => ((int)p.PeriodStart.DayOfWeek, p.PeriodStart.Hour))
                    .ToDictionary(
                        h => h.Key,
                        h => h.Where(p => p.Average.HasValue)
                               .Select(p => p.Average!.Value)
                               .ToList()));

        var opportunityArmIds  = new List<string>();
        var opportunityDetails = new Dictionary<string, (string Description, double InactiveFraction)>();

        foreach (var (armId, slotSamples) in metricsByResource)
        {
            // Only consider slots with ≥ 2 observations (need recurrence to identify a pattern)
            var slotAverages = slotSamples
                .Where(kv => kv.Value.Count >= 2)
                .ToDictionary(kv => kv.Key, kv => kv.Value.Average());

            if (slotAverages.Count < ScheduleOpportunityMinDistinctSlots) continue;

            var inactiveCount    = slotAverages.Values.Count(v => v < ScheduleOpportunityIdleThreshold);
            var inactiveFraction = (double)inactiveCount / slotAverages.Count;

            if (inactiveFraction < ScheduleOpportunityMinInactiveFraction) continue;
            if (inactiveFraction > ScheduleOpportunityMaxInactiveFraction) continue;

            var description = BuildScheduleDescription(slotAverages, ScheduleOpportunityIdleThreshold, inactiveFraction);
            if (description is null) continue;

            opportunityArmIds.Add(armId);
            opportunityDetails[armId] = (description, inactiveFraction);
        }

        if (opportunityArmIds.Count == 0) return [];

        var costCutoff = DateOnly.FromDateTime(now.AddDays(-30));
        var costLookup = await BuildMonthlyCostLookupAsync(opportunityArmIds, costCutoff, ct);

        var results = new List<Recommendation>();
        foreach (var armId in opportunityArmIds)
        {
            if (!candidateIndex.TryGetValue(armId, out var candidate)) continue;

            var (detail, inactiveFraction) = opportunityDetails[armId];
            var (cost, currency)           = costLookup.GetValueOrDefault(armId);
            var estimatedSaving            = cost > 0m ? Math.Round(cost * (decimal)inactiveFraction, 2) : (decimal?)null;
            var resourceLabel              = candidate.ArmResourceType.Contains("serverfarm", StringComparison.OrdinalIgnoreCase)
                                            ? "App Service Plan"
                                            : "Virtual machine";
            var sizeSuffix                 = candidate.SizeName is not null ? $" ({candidate.SizeName})" : string.Empty;

            results.Add(new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = armId,
                ResourceName           = candidate.Name,
                ResourceType           = candidate.ArmResourceType,
                ResourceGroup          = candidate.ResourceGroup,
                SubscriptionId         = candidate.SubscriptionId,
                SubscriptionName       = candidate.SubscriptionName,
                Category               = RecommendationCategory.ScheduleOpportunity,
                Severity               = estimatedSaving > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                EstimatedMonthlySaving = estimatedSaving,
                Currency               = currency,
                Detail                 = $"{resourceLabel} '{candidate.Name}'{sizeSuffix} shows a consistent business-hours usage pattern. {detail}",
                DetectedAt             = now,
            });
        }

        return results;
    }

    /// <summary>
    /// Analyses per-slot CPU averages and produces a human-readable description of the
    /// identified inactivity pattern and schedule suggestion.
    /// Returns <c>null</c> when no clear pattern can be determined (e.g. insufficient day coverage).
    /// </summary>
    private static string? BuildScheduleDescription(
        Dictionary<(int DayOfWeek, int Hour), double> slotAverages,
        double idleThreshold,
        double inactiveFraction)
    {
        // Compute per-day: what fraction of that day's observed hour-slots are idle?
        var dayInfo = Enumerable.Range(0, 7)
            .Select(d =>
            {
                var slots    = slotAverages.Where(s => s.Key.DayOfWeek == d).ToList();
                var observed = slots.Count;
                if (observed == 0) return new { Day = d, ObservedSlots = 0, InactiveFraction = 1.0 };
                var inactive = slots.Count(s => s.Value < idleThreshold);
                return new { Day = d, ObservedSlots = observed, InactiveFraction = (double)inactive / observed };
            })
            .ToList();

        // Require observations on at least 5 distinct days of the week to avoid false positives
        if (dayInfo.Count(d => d.ObservedSlots > 0) < 5) return null;

        var inactiveDays = dayInfo
            .Where(d => d.ObservedSlots > 0 && d.InactiveFraction >= 0.75)
            .Select(d => d.Day).OrderBy(d => d).ToList();
        var activeDays = dayInfo
            .Where(d => d.ObservedSlots > 0 && d.InactiveFraction < 0.75)
            .Select(d => d.Day).OrderBy(d => d).ToList();

        if (activeDays.Count == 0) return null;

        // On the active days, find the hours that are consistently active.
        // An hour counts only if it is above the idle threshold on a majority of the active
        // days that actually have an observation for that hour — this prevents a single
        // anomalous CPU spike (e.g. an OS update at 03:00 on one Monday) from stretching
        // the reported window across the entire day.
        var activeHourSet = new HashSet<int>();
        for (int h = 0; h < 24; h++)
        {
            var observations = slotAverages
                .Where(s => activeDays.Contains(s.Key.DayOfWeek) && s.Key.Hour == h)
                .ToList();
            if (observations.Count == 0) continue;
            var aboveThreshold = observations.Count(s => s.Value >= idleThreshold);
            // Require the hour to be active on a majority (>50%) of the active-day observations
            if ((double)aboveThreshold / observations.Count > 0.5)
                activeHourSet.Add(h);
        }

        if (activeHourSet.Count == 0) return null;

        // Find the longest contiguous run of active hours (with wrap-around support so that
        // e.g. 22:00–02:00 is handled correctly).  Using a doubled-array trick avoids special
        // casing the midnight boundary.
        int bestStart = -1, bestLen = 0;
        for (int s = 0; s < 24; s++)
        {
            if (!activeHourSet.Contains(s)) continue; // only start at an active hour
            int len = 0;
            while (len < 24 && activeHourSet.Contains((s + len) % 24))
                len++;
            if (len > bestLen) { bestLen = len; bestStart = s; }
        }

        // If the densest active window covers more than 16 hours the pattern is too broad
        // to produce a useful schedule recommendation (e.g. the resource appears active most
        // of the day).
        const int MaxScheduleWindowHours = 16;
        if (bestStart == -1 || bestLen > MaxScheduleWindowHours) return null;

        var startHour    = bestStart;
        // endHour is the exclusive end of the window.  % 24 turns e.g. 24 → 0 (midnight),
        // but for display we want "24:00" rather than "00:00" when the window ends at midnight.
        var endHourRaw   = bestStart + bestLen;           // un-modded: may exceed 23
        var endHourDisplay = endHourRaw % 24;             // for the time string; 0 shown as "00:00"
        var activeDayStr = FormatDayRange(activeDays);

        var detail = $"Analysis of the last 28 days shows peak activity between {startHour:D2}:00 and {endHourDisplay:D2}:00 UTC on {activeDayStr}";

        if (inactiveDays.Count > 0)
            detail += $", with near-zero CPU utilisation on {FormatDayRange(inactiveDays)}";

        detail += $". Implementing a scheduled start/stop cycle to match this pattern could reduce runtime charges by approximately {inactiveFraction:P0}";

        if (inactiveDays.Any(d => d is 0 or 6))
            detail += ", including full weekend cost elimination";

        detail += ". Note: all times are UTC — adjust for your local timezone when configuring schedules.";

        return detail;
    }

    /// <summary>
    /// Formats a list of day-of-week indices (0 = Sunday … 6 = Saturday) as a concise,
    /// human-readable range string (e.g. "Mon–Fri", "Sat–Sun", "Mon–Sat").
    /// </summary>
    private static string FormatDayRange(IReadOnlyList<int> days)
    {
        if (days.Count == 0) return string.Empty;
        if (days.Count == 7) return "every day";

        string[] names = ["Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
        int[]    sorted = [.. days.Order()];

        // Named common patterns
        if (sorted.SequenceEqual(new[] { 1, 2, 3, 4, 5 }))    return "Mon–Fri";
        if (sorted.SequenceEqual(new[] { 0, 6 }))              return "Sat–Sun";
        if (sorted.SequenceEqual(new[] { 1, 2, 3, 4, 5, 6 })) return "Mon–Sat";
        if (sorted.SequenceEqual(new[] { 0, 1, 2, 3, 4 }))    return "Sun–Thu";
        if (sorted.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 })) return "Sun–Fri";
        if (sorted.SequenceEqual(new[] { 2, 3, 4, 5, 6 }))    return "Tue–Sat";

        // Generic contiguous range
        if (sorted[^1] - sorted[0] == sorted.Length - 1)
            return $"{names[sorted[0]]}–{names[sorted[^1]]}";

        // Fallback: comma-separated day abbreviations
        return string.Join(", ", sorted.Select(d => names[d]));
    }

    /// <summary>
    /// Resources that are online but show zero activity over the last 7 days:
    /// SQL Databases with no successful connections, and App Service Plans with
    /// no inbound or outbound data transfer.
    /// </summary>
    private async Task<IEnumerable<Recommendation>> DetectUnusedResourcesAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var metricsCutoff      = now.AddDays(-MetricsMinimumDays);
        var metricsWindowStart = now.AddDays(-MetricsMinimumDays);
        var costCutoff         = DateOnly.FromDateTime(now.AddDays(-30));
        var results            = new List<Recommendation>();

        // --- SQL Databases: zero successful connections over 7 days ---
        var sqlDbs = await db.SqlDatabases
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.MetricsCollectedAt.HasValue
                     && d.MetricsCollectedAt.Value >= metricsCutoff
                     && d.Name != "master")
            .ToListAsync(ct);

        if (sqlDbs.Count > 0)
        {
            var sqlArmIds = sqlDbs.Select(d => d.ArmResourceId).ToList();

            var connectionPoints = await metricRepository.GetSeriesForResourcesAsync(
                sqlArmIds, SqlDatabaseEnricher.MetricConnectionsSuccessful, metricsWindowStart, ct);

            var connectionsByResource = connectionPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Where(p => p.Total.HasValue).ToList());

            var unusedSqlIds = sqlDbs
                .Where(d =>
                {
                    var pts = connectionsByResource.GetValueOrDefault(d.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Total == 0);
                })
                .Select(d => d.ArmResourceId)
                .ToList();

            if (unusedSqlIds.Count > 0)
            {
                var costLookup  = await BuildMonthlyCostLookupAsync(unusedSqlIds, costCutoff, ct);
                var sqlLookup   = sqlDbs.ToDictionary(d => d.ArmResourceId);

                foreach (var armId in unusedSqlIds)
                {
                    var d = sqlLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = d.Name,
                        ResourceType           = d.ArmResourceType,
                        ResourceGroup          = d.ResourceGroup,
                        SubscriptionId         = d.SubscriptionId,
                        SubscriptionName       = d.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"SQL Database '{d.Name}' on server '{d.ServerName ?? "unknown"}' has recorded " +
                                                 $"zero successful connections over the last {MetricsMinimumDays} days. " +
                                                 $"The database is online but does not appear to be in use. " +
                                                 $"Consider deleting or archiving it to avoid unnecessary charges.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- App Service Plans: zero data in/out over 7 days ---
        var plans = await db.AppServicePlans
            .Where(p => subIds.Contains(p.SubscriptionId)
                     && p.DeletedAt == null
                     && p.MetricsCollectedAt.HasValue
                     && p.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (plans.Count > 0)
        {
            var planArmIds = plans.Select(p => p.ArmResourceId).ToList();

            var dataInPoints  = await metricRepository.GetSeriesForResourcesAsync(
                planArmIds, AppServicePlanEnricher.MetricDataInMb, metricsWindowStart, ct);
            var dataOutPoints = await metricRepository.GetSeriesForResourcesAsync(
                planArmIds, AppServicePlanEnricher.MetricDataOutMb, metricsWindowStart, ct);

            var dataInByResource = dataInPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());
            var dataOutByResource = dataOutPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());

            var unusedPlanIds = plans
                .Where(p =>
                {
                    var inPts  = dataInByResource.GetValueOrDefault(p.ArmResourceId);
                    var outPts = dataOutByResource.GetValueOrDefault(p.ArmResourceId);
                    if ((inPts?.Count ?? 0) + (outPts?.Count ?? 0) < UnusedMinimumDataPoints) return false;
                    var inZero  = inPts  is null || inPts.All(pt => pt.Total == 0);
                    var outZero = outPts is null || outPts.All(pt => pt.Total == 0);
                    return inZero && outZero;
                })
                .Select(p => p.ArmResourceId)
                .ToList();

            if (unusedPlanIds.Count > 0)
            {
                var costLookup = await BuildMonthlyCostLookupAsync(unusedPlanIds, costCutoff, ct);
                var planLookup = plans.ToDictionary(p => p.ArmResourceId);

                foreach (var armId in unusedPlanIds)
                {
                    var p = planLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = p.Name,
                        ResourceType           = p.ArmResourceType,
                        ResourceGroup          = p.ResourceGroup,
                        SubscriptionId         = p.SubscriptionId,
                        SubscriptionName       = p.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"App Service Plan '{p.Name}' ({p.PricingTier ?? "unknown tier"}) has recorded " +
                                                 $"zero network data transfer (in and out) over the last {MetricsMinimumDays} days. " +
                                                 $"This plan appears to have no active workloads. " +
                                                 $"Consider deleting it or migrating its apps to a different plan.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- Logic Apps: zero runs started over 7 days (enabled workflows only) ---
        var logicApps = await db.LogicApps
            .Where(l => subIds.Contains(l.SubscriptionId)
                     && l.DeletedAt == null
                     && l.MetricsCollectedAt.HasValue
                     && l.MetricsCollectedAt.Value >= metricsCutoff
                     && l.State != "Disabled")
            .ToListAsync(ct);

        if (logicApps.Count > 0)
        {
            var logicArmIds = logicApps.Select(l => l.ArmResourceId).ToList();

            var runPoints = await metricRepository.GetSeriesForResourcesAsync(
                logicArmIds, LogicAppEnricher.MetricRunsStarted, metricsWindowStart, ct);

            var runsByResource = runPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());

            var unusedLogicIds = logicApps
                .Where(l =>
                {
                    var pts = runsByResource.GetValueOrDefault(l.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Total == 0);
                })
                .Select(l => l.ArmResourceId)
                .ToList();

            if (unusedLogicIds.Count > 0)
            {
                var costLookup  = await BuildMonthlyCostLookupAsync(unusedLogicIds, costCutoff, ct);
                var logicLookup = logicApps.ToDictionary(l => l.ArmResourceId);

                foreach (var armId in unusedLogicIds)
                {
                    var l = logicLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = l.Name,
                        ResourceType           = l.ArmResourceType,
                        ResourceGroup          = l.ResourceGroup,
                        SubscriptionId         = l.SubscriptionId,
                        SubscriptionName       = l.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"Logic App '{l.Name}' is enabled but has recorded zero workflow runs " +
                                                 $"over the last {MetricsMinimumDays} days. " +
                                                 $"Consider disabling or deleting it if it is no longer needed.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- Function Apps: zero executions over 7 days ---
        var functionApps = await db.FunctionApps
            .Where(f => subIds.Contains(f.SubscriptionId)
                     && f.DeletedAt == null
                     && f.MetricsCollectedAt.HasValue
                     && f.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (functionApps.Count > 0)
        {
            var funcArmIds = functionApps.Select(f => f.ArmResourceId).ToList();

            var execPoints = await metricRepository.GetSeriesForResourcesAsync(
                funcArmIds, AppServiceEnricher.MetricFunctionExecutionCount, metricsWindowStart, ct);

            var execsByResource = execPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());

            var unusedFuncIds = functionApps
                .Where(f =>
                {
                    var pts = execsByResource.GetValueOrDefault(f.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Total == 0);
                })
                .Select(f => f.ArmResourceId)
                .ToList();

            if (unusedFuncIds.Count > 0)
            {
                var costLookup = await BuildMonthlyCostLookupAsync(unusedFuncIds, costCutoff, ct);
                var funcLookup = functionApps.ToDictionary(f => f.ArmResourceId);

                foreach (var armId in unusedFuncIds)
                {
                    var f = funcLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = f.Name,
                        ResourceType           = f.ArmResourceType,
                        ResourceGroup          = f.ResourceGroup,
                        SubscriptionId         = f.SubscriptionId,
                        SubscriptionName       = f.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"Function App '{f.Name}' ({f.PricingTier ?? "unknown plan"}) has recorded " +
                                                 $"zero function executions over the last {MetricsMinimumDays} days. " +
                                                 $"Consider deleting it if it is no longer needed.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- Storage Accounts: zero transactions over 7 days ---
        var storageAccounts = await db.StorageAccounts
            .Where(s => subIds.Contains(s.SubscriptionId)
                     && s.DeletedAt == null
                     && s.MetricsCollectedAt.HasValue
                     && s.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (storageAccounts.Count > 0)
        {
            var storageArmIds = storageAccounts.Select(s => s.ArmResourceId).ToList();

            var txPoints = await metricRepository.GetSeriesForResourcesAsync(
                storageArmIds, StorageAccountEnricher.MetricTransactions, metricsWindowStart, ct);

            var txByResource = txPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());

            var unusedStorageIds = storageAccounts
                .Where(s =>
                {
                    var pts = txByResource.GetValueOrDefault(s.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Total == 0);
                })
                .Select(s => s.ArmResourceId)
                .ToList();

            if (unusedStorageIds.Count > 0)
            {
                var costLookup    = await BuildMonthlyCostLookupAsync(unusedStorageIds, costCutoff, ct);
                var storageLookup = storageAccounts.ToDictionary(s => s.ArmResourceId);

                foreach (var armId in unusedStorageIds)
                {
                    var s = storageLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = s.Name,
                        ResourceType           = s.ArmResourceType,
                        ResourceGroup          = s.ResourceGroup,
                        SubscriptionId         = s.SubscriptionId,
                        SubscriptionName       = s.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"Storage account '{s.Name}' ({s.SkuName ?? s.Kind ?? "unknown SKU"}) has recorded " +
                                                 $"zero transactions (reads, writes, and deletes) over the last {MetricsMinimumDays} days. " +
                                                 $"Consider deleting it if the stored data is no longer needed.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- Cosmos DB Accounts: zero request units consumed over 7 days ---
        var cosmosAccounts = await db.CosmosDbAccounts
            .Where(c => subIds.Contains(c.SubscriptionId)
                     && c.DeletedAt == null
                     && c.MetricsCollectedAt.HasValue
                     && c.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (cosmosAccounts.Count > 0)
        {
            var cosmosArmIds = cosmosAccounts.Select(c => c.ArmResourceId).ToList();

            var ruPoints = await metricRepository.GetSeriesForResourcesAsync(
                cosmosArmIds, CosmosDbAccountEnricher.MetricTotalRequestUnits, metricsWindowStart, ct);

            var ruByResource = ruPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Total.HasValue).ToList());

            var unusedCosmosIds = cosmosAccounts
                .Where(c =>
                {
                    var pts = ruByResource.GetValueOrDefault(c.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Total == 0);
                })
                .Select(c => c.ArmResourceId)
                .ToList();

            if (unusedCosmosIds.Count > 0)
            {
                var costLookup   = await BuildMonthlyCostLookupAsync(unusedCosmosIds, costCutoff, ct);
                var cosmosLookup = cosmosAccounts.ToDictionary(c => c.ArmResourceId);

                foreach (var armId in unusedCosmosIds)
                {
                    var c = cosmosLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = c.Name,
                        ResourceType           = c.ArmResourceType,
                        ResourceGroup          = c.ResourceGroup,
                        SubscriptionId         = c.SubscriptionId,
                        SubscriptionName       = c.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"Cosmos DB account '{c.Name}' ({c.ApiKind ?? "SQL"} API) has consumed " +
                                                 $"zero request units over the last {MetricsMinimumDays} days. " +
                                                 $"The account is running but receiving no reads or writes. " +
                                                 $"Consider deleting it if it is no longer needed.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- Redis Caches: zero operations per second over 7 days ---
        // Uses Average (not Total) since operationsPerSecond is a rate metric.
        var redisCaches = await db.RedisCaches
            .Where(r => subIds.Contains(r.SubscriptionId)
                     && r.DeletedAt == null
                     && r.MetricsCollectedAt.HasValue
                     && r.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (redisCaches.Count > 0)
        {
            var redisArmIds = redisCaches.Select(r => r.ArmResourceId).ToList();

            var opsPoints = await metricRepository.GetSeriesForResourcesAsync(
                redisArmIds, RedisCacheEnricher.MetricOperationsPerSec, metricsWindowStart, ct);

            var opsByResource = opsPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Average.HasValue).ToList());

            var unusedRedisIds = redisCaches
                .Where(r =>
                {
                    var pts = opsByResource.GetValueOrDefault(r.ArmResourceId);
                    return pts is not null && pts.Count >= UnusedMinimumDataPoints && pts.All(p => p.Average == 0);
                })
                .Select(r => r.ArmResourceId)
                .ToList();

            if (unusedRedisIds.Count > 0)
            {
                var costLookup  = await BuildMonthlyCostLookupAsync(unusedRedisIds, costCutoff, ct);
                var redisLookup = redisCaches.ToDictionary(r => r.ArmResourceId);

                foreach (var armId in unusedRedisIds)
                {
                    var r = redisLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = r.Name,
                        ResourceType           = r.ArmResourceType,
                        ResourceGroup          = r.ResourceGroup,
                        SubscriptionId         = r.SubscriptionId,
                        SubscriptionName       = r.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"Redis Cache '{r.Name}' ({($"{r.Sku ?? "unknown SKU"} {r.Size ?? string.Empty}").Trim()}) has recorded " +
                                                 $"zero cache operations per second over the last {MetricsMinimumDays} days. " +
                                                 $"No application appears to be reading from or writing to this cache. " +
                                                 $"Consider deleting it if it is no longer needed.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        // --- AKS Clusters: near-zero CPU across all nodes over 7 days ---
        // A cluster with only system pods typically runs at ~1–2% CPU.
        // Below UnusedAksCpuThreshold across the entire window suggests no user workloads are scheduled.
        var aksClusters = await db.AksClusters
            .Where(a => subIds.Contains(a.SubscriptionId)
                     && a.DeletedAt == null
                     && a.MetricsCollectedAt.HasValue
                     && a.MetricsCollectedAt.Value >= metricsCutoff)
            .ToListAsync(ct);

        if (aksClusters.Count > 0)
        {
            var aksArmIds = aksClusters.Select(a => a.ArmResourceId).ToList();

            var cpuPoints = await metricRepository.GetSeriesForResourcesAsync(
                aksArmIds, AksClusterEnricher.MetricCpuPercent, metricsWindowStart, ct);

            var cpuByResource = cpuPoints
                .GroupBy(p => p.ResourceArmId)
                .ToDictionary(g => g.Key, g => g.Where(p => p.Average.HasValue).ToList());

            var unusedAksIds = aksClusters
                .Where(a =>
                {
                    var pts = cpuByResource.GetValueOrDefault(a.ArmResourceId);
                    return pts is not null
                        && pts.Count >= UnusedMinimumDataPoints
                        && pts.All(p => p.Average < UnusedAksCpuThreshold);
                })
                .Select(a => a.ArmResourceId)
                .ToList();

            if (unusedAksIds.Count > 0)
            {
                var costLookup = await BuildMonthlyCostLookupAsync(unusedAksIds, costCutoff, ct);
                var aksLookup  = aksClusters.ToDictionary(a => a.ArmResourceId);

                foreach (var armId in unusedAksIds)
                {
                    var a = aksLookup[armId];
                    var (cost, currency) = costLookup.GetValueOrDefault(armId);
                    var avgCpu = cpuByResource[armId].Average(p => p.Average!.Value);

                    results.Add(new Recommendation
                    {
                        Id                     = Guid.NewGuid(),
                        ResourceArmId          = armId,
                        ResourceName           = a.Name,
                        ResourceType           = a.ArmResourceType,
                        ResourceGroup          = a.ResourceGroup,
                        SubscriptionId         = a.SubscriptionId,
                        SubscriptionName       = a.SubscriptionName,
                        Category               = RecommendationCategory.UnusedResource,
                        Severity               = cost > 50m ? RecommendationSeverity.High : RecommendationSeverity.Medium,
                        EstimatedMonthlySaving = cost > 0m ? cost : null,
                        Currency               = currency,
                        Detail                 = $"AKS cluster '{a.Name}' (Kubernetes {a.KubernetesVersion ?? "unknown version"}) has averaged " +
                                                 $"only {avgCpu:F1}% node CPU over the last {MetricsMinimumDays} days — consistent with " +
                                                 $"system pods only, with no user workloads scheduled. " +
                                                 $"Consider deleting the cluster or consolidating workloads from other clusters onto it.",
                        DetectedAt             = now,
                    });
                }
            }
        }

        return results;
    }

    /// <summary>
    /// Resources not using Azure Hybrid Benefit where it could be applied:
    /// Windows VMs and VMSS (Windows Server licence), and vCore SQL Databases (SQL Server licence).
    /// </summary>
    private async Task<IEnumerable<Recommendation>> DetectHybridBenefitOpportunitiesAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var cutoff  = DateOnly.FromDateTime(now.AddDays(-30));
        var results = new List<Recommendation>();

        // --- Windows VMs ---
        // Skip deallocated VMs — no compute charges, so no licence charge either.
        var vms = await db.VirtualMachines
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.OsType != null && v.OsType.ToLower() == "windows"
                     && v.LicenseType != "Windows_Server"
                     && v.VmSize != null
                     && !string.IsNullOrEmpty(v.Location)
                     && (v.Status == null || !v.Status.ToLower().Contains("deallocated")))
            .ToListAsync(ct);

        if (vms.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(vms.Select(v => v.ArmResourceId).ToList(), cutoff, ct);
            foreach (var v in vms)
            {
                var (cost, currency)  = costLookup.GetValueOrDefault(v.ArmResourceId);
                var licenseFraction   = await retailPrices.GetHybridBenefitSavingsFractionAsync(v.VmSize!, v.Location, ct);
                var (saving, detail)  = ComputeWindowsAhubSaving(cost, currency, licenseFraction);
                results.Add(BuildAhubRecommendation(v, now,
                    $"Windows VM '{v.Name}' ({v.VmSize}) is not using Azure Hybrid Benefit. " +
                    $"If you have eligible Windows Server licences with active Software Assurance, " +
                    $"enabling Azure Hybrid Benefit would remove the Windows Server licence charge from this VM.{detail}",
                    saving, currency));
            }
        }

        // --- Windows Virtual Machine Scale Sets ---
        var vmssList = await db.VirtualMachineScaleSets
            .Where(v => subIds.Contains(v.SubscriptionId)
                     && v.DeletedAt == null
                     && v.OsType != null && v.OsType.ToLower() == "windows"
                     && v.LicenseType != "Windows_Server"
                     && v.SkuName != null
                     && !string.IsNullOrEmpty(v.Location))
            .ToListAsync(ct);

        if (vmssList.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(vmssList.Select(v => v.ArmResourceId).ToList(), cutoff, ct);
            foreach (var v in vmssList)
            {
                var (cost, currency)  = costLookup.GetValueOrDefault(v.ArmResourceId);
                var licenseFraction   = await retailPrices.GetHybridBenefitSavingsFractionAsync(v.SkuName!, v.Location, ct);
                var (saving, detail)  = ComputeWindowsAhubSaving(cost, currency, licenseFraction);
                results.Add(BuildAhubRecommendation(v, now,
                    $"Windows VM Scale Set '{v.Name}' ({v.SkuName}) is not using Azure Hybrid Benefit. " +
                    $"If you have eligible Windows Server licences with active Software Assurance, " +
                    $"enabling Azure Hybrid Benefit would remove the Windows Server licence charge from this scale set.{detail}",
                    saving, currency));
            }
        }

        // --- SQL Databases (vCore, LicenseIncluded only — not DTU, not already AHUB) ---
        var sqlDbs = await db.SqlDatabases
            .Where(d => subIds.Contains(d.SubscriptionId)
                     && d.DeletedAt == null
                     && d.PurchasingModel != "DTU"
                     && d.LicenseType == "LicenseIncluded"
                     && d.ServiceObjective != null
                     && !string.IsNullOrEmpty(d.Location)
                     && d.Name != "master")
            .ToListAsync(ct);

        if (sqlDbs.Count > 0)
        {
            var costLookup = await BuildMonthlyCostLookupAsync(sqlDbs.Select(d => d.ArmResourceId).ToList(), cutoff, ct);
            foreach (var d in sqlDbs)
            {
                var (cost, currency) = costLookup.GetValueOrDefault(d.ArmResourceId);
                var licenseFraction  = await retailPrices.GetSqlHybridBenefitSavingsFractionAsync(d.ServiceObjective!, d.Location, ct);

                decimal? estimatedSaving = cost > 0m && licenseFraction.HasValue
                    ? Math.Round(cost * (decimal)licenseFraction.Value, 2)
                    : null;

                var savingDetail = estimatedSaving.HasValue
                    ? $" Based on live pricing, the SQL Server licence accounts for approximately " +
                      $"{licenseFraction:P0} of the database cost, representing an estimated saving of " +
                      $"{currency} {estimatedSaving:N2}/month."
                    : string.Empty;

                results.Add(new Recommendation
                {
                    Id                     = Guid.NewGuid(),
                    ResourceArmId          = d.ArmResourceId,
                    ResourceName           = d.Name,
                    ResourceType           = d.ArmResourceType,
                    ResourceGroup          = d.ResourceGroup,
                    SubscriptionId         = d.SubscriptionId,
                    SubscriptionName       = d.SubscriptionName,
                    Category               = RecommendationCategory.HybridBenefitOpportunity,
                    Severity               = estimatedSaving > 50m ? RecommendationSeverity.High
                                           : estimatedSaving > 10m ? RecommendationSeverity.Medium
                                           : RecommendationSeverity.Low,
                    EstimatedMonthlySaving = estimatedSaving,
                    Currency               = currency,
                    Detail                 = $"SQL Database '{d.Name}' on server '{d.ServerName ?? "unknown"}' " +
                                             $"({d.Edition} {d.ServiceObjective}) is not using Azure Hybrid Benefit. " +
                                             $"If you have eligible SQL Server licences with active Software Assurance, " +
                                             $"switching to BasePrice licensing would eliminate the SQL Server licence charge.{savingDetail}",
                    DetectedAt             = now,
                });
            }
        }

        return results;
    }

    private static (decimal? Saving, string Detail) ComputeWindowsAhubSaving(
        decimal cost, string? currency, double? licenseFraction)
    {
        if (cost <= 0m || !licenseFraction.HasValue) return (null, string.Empty);
        var saving = Math.Round(cost * (decimal)licenseFraction.Value, 2);
        var detail = $" Based on live pricing, the Windows Server licence accounts for " +
                     $"approximately {licenseFraction:P0} of the VM cost, " +
                     $"representing an estimated saving of {currency} {saving:N2}/month.";
        return (saving, detail);
    }

    private static Recommendation BuildAhubRecommendation(
        AzureResourceBase r, DateTime now, string detail, decimal? estimatedSaving, string? currency) =>
        new()
        {
            Id                     = Guid.NewGuid(),
            ResourceArmId          = r.ArmResourceId,
            ResourceName           = r.Name,
            ResourceType           = r.ArmResourceType,
            ResourceGroup          = r.ResourceGroup,
            SubscriptionId         = r.SubscriptionId,
            SubscriptionName       = r.SubscriptionName,
            Category               = RecommendationCategory.HybridBenefitOpportunity,
            Severity               = estimatedSaving > 50m ? RecommendationSeverity.High
                                   : estimatedSaving > 10m ? RecommendationSeverity.Medium
                                   : RecommendationSeverity.Low,
            EstimatedMonthlySaving = estimatedSaving,
            Currency               = currency,
            Detail                 = detail,
            DetectedAt             = now,
        };

    /// <summary>
    /// Any resource whose <c>ExpiresAt</c> date is in the past — signalling that the team
    /// tagged it with an intended lifetime that has now elapsed.
    /// Severity escalates with the number of days overdue:
    /// &lt;7 days → Medium, 7–30 days → High, &gt;30 days → Critical.
    /// </summary>
    private async Task<IEnumerable<Recommendation>> DetectExpiredResourcesAsync(
        List<string> subIds, DateTime now, CancellationToken ct)
    {
        var resources = await db.AllResources
            .Where(r => subIds.Contains(r.SubscriptionId)
                     && r.ExpiresAt != null
                     && r.ExpiresAt < now)
            .ToListAsync(ct);

        if (resources.Count == 0) return [];

        var cutoff = DateOnly.FromDateTime(now.AddDays(-30));
        var armIds = resources.Select(r => r.ArmResourceId).ToList();
        var costLookup = await BuildMonthlyCostLookupAsync(armIds, cutoff, ct);

        return resources.Select(r =>
        {
            var daysOverdue = (int)(now - r.ExpiresAt!.Value).TotalDays;
            var severity = daysOverdue > 30 ? RecommendationSeverity.Critical
                         : daysOverdue >= 7 ? RecommendationSeverity.High
                         : RecommendationSeverity.Medium;

            var (cost, currency) = costLookup.GetValueOrDefault(r.ArmResourceId);
            var dailyCost = cost > 0m ? cost / 30m : (decimal?)null;
            var costDetail = dailyCost.HasValue
                ? $" It is currently incurring an estimated {currency} {dailyCost:N2}/day in charges."
                : string.Empty;

            return new Recommendation
            {
                Id                     = Guid.NewGuid(),
                ResourceArmId          = r.ArmResourceId,
                ResourceName           = r.Name,
                ResourceType           = r.ArmResourceType,
                ResourceGroup          = r.ResourceGroup,
                SubscriptionId         = r.SubscriptionId,
                SubscriptionName       = r.SubscriptionName,
                Category               = RecommendationCategory.ExpiredResource,
                Severity               = severity,
                EstimatedMonthlySaving = cost > 0m ? cost : null,
                Currency               = currency,
                Detail                 = $"Resource '{r.Name}' ({r.ResourceTypeFriendly}) expired on " +
                                         $"{r.ExpiresAt:yyyy-MM-dd} — {daysOverdue} day{(daysOverdue == 1 ? "" : "s")} ago.{costDetail} " +
                                         $"Review whether this resource is still required and delete it if not.",
                DetectedAt             = now,
            };
        });
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    /// <summary>
    /// Returns <c>true</c> if the Azure VM size has at least one smaller tier available
    /// in the same family, i.e. right-sizing is a meaningful recommendation.
    /// Azure size names follow the pattern <c>Standard_{Family}{vCPUs}[suffix]</c>.
    /// A VM already at 1 vCPU has nothing to downsize to in the same family.
    /// When the size is unknown or cannot be parsed we conservatively return <c>true</c>
    /// so the recommendation is still raised.
    /// </summary>
    private static bool VmHasSmallerTier(string? vmSize)
    {
        if (string.IsNullOrWhiteSpace(vmSize)) return true;

        // Match the first run of digits after the family letters, e.g.:
        //   Standard_B1s      → 1
        //   Standard_D2s_v3   → 2
        //   Standard_E8s_v5   → 8
        //   Standard_F16s_v2  → 16
        var match = System.Text.RegularExpressions.Regex.Match(
            vmSize, @"^Standard_[A-Za-z]+(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var vCpus))
            return true; // can't determine; don't suppress the recommendation

        return vCpus > 1;
    }

    /// <summary>
    /// Returns <c>true</c> if the App Service Plan pricing tier has at least one smaller tier
    /// available within the same tier family.
    /// Tier names follow the pattern <c>{Family}{Size}[version]</c> (e.g. B2, S3, P2v3, I1v2).
    /// A plan already at size 1 (B1, S1, P1v2, I1, F1, D1, etc.) is already the floor of its
    /// family — there is no smaller option within that family.
    /// When the tier is unknown or cannot be parsed we conservatively return <c>true</c>.
    /// </summary>
    private static bool AspHasSmallerTier(string? pricingTier)
    {
        if (string.IsNullOrWhiteSpace(pricingTier)) return true;

        // Extract the first run of digits in the tier name:
        //   B2    → 2,  S3   → 3,  P2v3 → 2,  I1v2 → 1,  F1 → 1,  D1 → 1
        var match = System.Text.RegularExpressions.Regex.Match(pricingTier, @"(\d+)");

        if (!match.Success || !int.TryParse(match.Groups[1].Value, out var size))
            return true;

        return size > 1;
    }

    /// <summary>
    /// Returns <c>true</c> if the SQL Database has at least one smaller tier available
    /// within the same purchasing model, i.e. right-sizing is a meaningful recommendation.
    /// <list type="bullet">
    ///   <item>DTU model: Basic (5 DTUs) is the absolute floor — nothing smaller exists.</item>
    ///   <item>vCore model: 2 vCores is the smallest General Purpose allocation.</item>
    /// </list>
    /// When capacity is unknown we conservatively return <c>true</c>.
    /// </summary>
    private static bool SqlDbHasSmallerTier(string? purchasingModel, int? skuCapacity)
    {
        if (skuCapacity is null) return true;

        return purchasingModel == "DTU"
            ? skuCapacity > 5    // Basic = 5 DTUs is the floor
            : skuCapacity > 2;   // GP_Gen5_2 = 2 vCores is the floor
    }

    /// <summary>
    /// Builds a lookup of ARM resource ID → (estimated monthly cost, currency)
    /// from the last 30 days of daily cost rows.
    /// </summary>
    private async Task<Dictionary<string, (decimal Cost, string? Currency)>> BuildMonthlyCostLookupAsync(
        List<string> armIds, DateOnly cutoff, CancellationToken ct)
    {
        if (armIds.Count == 0) return [];

        var rows = await db.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
            .GroupBy(c => new { c.ResourceArmId, c.Currency })
            .Select(g => new
            {
                g.Key.ResourceArmId,
                g.Key.Currency,
                TotalCost = g.Sum(c => c.Cost),
                Days      = g.Count(),
            })
            .ToListAsync(ct);

        // Project to estimated monthly cost (extrapolate from actual days of data to 30 days)
        return rows
            .GroupBy(r => r.ResourceArmId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var dominant = g.OrderByDescending(x => x.TotalCost).First();
                    var days     = Math.Max(dominant.Days, 1);
                    var monthly  = Math.Round(dominant.TotalCost / days * 30m, 4);
                    return (monthly, (string?)dominant.Currency);
                });
    }
}
