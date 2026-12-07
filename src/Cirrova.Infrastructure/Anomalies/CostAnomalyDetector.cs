using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Alerting;
using Cirrova.Infrastructure.Collection;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Anomalies;

/// <summary>
/// Analyses recent daily cost data against a rolling baseline and produces
/// <see cref="CostAnomaly"/> records for resources whose spend has deviated
/// significantly from their historical average.
/// </summary>
public class CostAnomalyDetector(
    CirrovaDbContext db,
    ICostAnomalyRepository repository,
    IAuditLogger auditLogger,
    IEmailService emailService,
    ITeamsNotificationService teamsNotificationService,
    ISlackNotificationService slackNotificationService,
    IWebhookService webhookService,
    IAlertDispatcher alertDispatcher,
    IPlatformSettingsRepository platformSettingsRepository,
    IResourceRepository resourceRepository,
    IConfiguration configuration,
    ILogger<CostAnomalyDetector> logger) : ICostAnomalyDetector
{
    private const int LookbackDays = 30;
    private const int MinBaselineDays = 14;
    private const int BaselineWindowDays = 21;
    private const int RecentWindowDays = 7;
    private const decimal LowCostThreshold = 0.50m;

    /// <summary>
    /// Floor applied when a tenancy has not set its own <c>AnomalyMinDailyIncrease</c>. A
    /// statistically significant deviation on a resource costing pennies a day is noise, not a
    /// finding — without a floor, a stable resource with a near-zero standard deviation trips
    /// the sigma test on a couple of cents' movement.
    /// </summary>
    private const decimal DefaultMinDailyIncrease = 0.50m;

    // Default sigma thresholds
    private const double HighSigma = 3.0;
    private const double MediumSigma = 2.0;
    private const double LowSigma = 1.5;

    // Default percentage thresholds
    private const double HighPercent = 1.00;   // 100%
    private const double MediumPercent = 0.50;  // 50%
    private const double LowPercent = 0.25;     // 25%

    private sealed record TenancyThresholds(decimal? MinDailyIncrease, decimal? MinPercentageIncrease);

    public async Task DetectAsync(IEnumerable<string> subscriptionIds, CancellationToken ct = default)
    {
        var subIds = subscriptionIds.ToList();
        if (subIds.Count == 0) return;

        logger.LogInformation(
            "CostAnomalyDetector: analysing {Count} subscription(s)", subIds.Count);

        // Azure's cost data for the current UTC day is always partial — Cost Management runs
        // ~24-48 h behind — so today's row understates the day. Including it drags the recent
        // window average down and makes the notification figures contradict each other
        // ("last 24 hours" reading below the baseline on a resource flagged as above it).
        // Analyse complete days only.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var lastCompleteDay = today.AddDays(-1);
        var cutoff = today.AddDays(-LookbackDays);

        // 1. Get ARM IDs for the subscriptions, then load their cost data
        var resourcesInScope = await db.AllResources
            .AsNoTracking()
            .Where(r => subIds.Contains(r.SubscriptionId))
            .Select(r => new { r.ArmResourceId, r.SubscriptionId })
            .ToListAsync(ct);

        var armIdSet = resourcesInScope
            .Select(r => r.ArmResourceId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Build a lookup from ARM subscription ID → tenancy thresholds
        var subscriptionTenancyMap = await db.AzureSubscriptions
            .AsNoTracking()
            .Where(s => subIds.Contains(s.SubscriptionId))
            .Select(s => new { s.SubscriptionId, s.TenancyId })
            .ToListAsync(ct);

        var tenancyIds = subscriptionTenancyMap.Select(s => s.TenancyId).Distinct().ToList();

        var tenancyThresholdMap = await db.AzureTenancies
            .AsNoTracking()
            .Where(t => tenancyIds.Contains(t.Id))
            .Select(t => new { t.Id, t.Name, t.OrganisationId, t.AnomalyMinDailyIncrease, t.AnomalyMinPercentageIncrease, t.AnomalyAlertRecipientsJson, t.TeamsWebhookUrl, t.SlackWebhookUrl })
            .ToListAsync(ct);

        var tenancyById = tenancyThresholdMap.ToDictionary(
            t => t.Id,
            t => new TenancyThresholds(t.AnomalyMinDailyIncrease, t.AnomalyMinPercentageIncrease));

        var tenancyOrgId = tenancyThresholdMap.ToDictionary(t => t.Id, t => t.OrganisationId);

        var tenancyAlertRecipients = tenancyThresholdMap.ToDictionary(
            t => t.Id,
            t => (Name: t.Name, Recipients: string.IsNullOrWhiteSpace(t.AnomalyAlertRecipientsJson)
                ? (IReadOnlyList<string>)[]
                : System.Text.Json.JsonSerializer.Deserialize<List<string>>(t.AnomalyAlertRecipientsJson) ?? []));

        var tenancyTeamsWebhook = tenancyThresholdMap
            .Where(t => !string.IsNullOrWhiteSpace(t.TeamsWebhookUrl))
            .ToDictionary(t => t.Id, t => t.TeamsWebhookUrl!);

        var tenancySlackWebhook = tenancyThresholdMap
            .Where(t => !string.IsNullOrWhiteSpace(t.SlackWebhookUrl))
            .ToDictionary(t => t.Id, t => t.SlackWebhookUrl!);

        // A subscription may appear in multiple tenancies; deduplicate by taking the first match.
        var dedupedSubTenancyMap = subscriptionTenancyMap
            .GroupBy(s => s.SubscriptionId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        var subToTenancy = dedupedSubTenancyMap.ToDictionary(
            s => s.SubscriptionId,
            s => tenancyById.GetValueOrDefault(s.TenancyId) ?? new TenancyThresholds(null, null),
            StringComparer.OrdinalIgnoreCase);

        var subToOrgId = dedupedSubTenancyMap.ToDictionary(
            s => s.SubscriptionId,
            s => tenancyOrgId.GetValueOrDefault(s.TenancyId),
            StringComparer.OrdinalIgnoreCase);

        var subToTenancyId = dedupedSubTenancyMap.ToDictionary(
            s => s.SubscriptionId,
            s => s.TenancyId,
            StringComparer.OrdinalIgnoreCase);

        // Build lookup from resource ARM ID → tenancy thresholds
        var armIdToSubscription = resourcesInScope.ToDictionary(
            r => r.ArmResourceId,
            r => r.SubscriptionId,
            StringComparer.OrdinalIgnoreCase);

        var filteredCosts = await db.ResourceDailyCosts
            .AsNoTracking()
            .Where(c => c.Date >= cutoff && c.Date <= lastCompleteDay)
            .Select(c => new { c.ResourceArmId, c.Date, c.Cost, c.Currency })
            .ToListAsync(ct);

        var grouped = filteredCosts
            .Where(c => armIdSet.Contains(c.ResourceArmId))
            .GroupBy(c => (c.ResourceArmId, c.Currency))
            .ToList();

        // 2. Load resource metadata for enriching anomaly records
        var resourceList = await db.AllResources
            .AsNoTracking()
            .Where(r => subIds.Contains(r.SubscriptionId))
            .Select(r => new
            {
                r.ArmResourceId,
                r.Name,
                r.ArmResourceType,
                r.ResourceGroup,
                r.SubscriptionId,
                r.SubscriptionName,
            })
            .ToListAsync(ct);

        var resourceLookup = resourceList.ToDictionary(
            r => r.ArmResourceId, StringComparer.OrdinalIgnoreCase);

        // 3. Load existing anomalies — Active/Acknowledged plus recently Resolved ones so that
        //    recurring conditions reactivate the original record rather than spawning a duplicate.
        var since = DateTime.UtcNow.AddDays(-LookbackDays);
        var existingAnomalies = await repository.GetRecentForSubscriptionsAsync(subIds, since, ct);
        var existingByKey = new Dictionary<string, CostAnomaly>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in existingAnomalies)
            existingByKey.TryAdd($"{a.ResourceArmId}\0{a.Currency}", a);

        var toUpsert = new List<CostAnomaly>();
        var newAnomalies = new List<CostAnomaly>();
        var detectedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int newCount = 0, updatedCount = 0;

        // 4. Analyse each resource
        foreach (var group in grouped)
        {
            var (armId, currency) = group.Key;
            var points = group.OrderBy(c => c.Date).ToList();

            if (points.Count < MinBaselineDays)
            {
                // Newly-billing resource: credit-funded subscriptions produce no cost rows for
                // zero-charge periods, so there is no baseline to analyse statistically.
                // Raise a High anomaly if any day in the recent window exceeds the meaningful cost threshold.
                var newBillingRecentCutoff = lastCompleteDay.AddDays(-RecentWindowDays);
                var newBillingRecentPoints = points.Where(p => p.Date > newBillingRecentCutoff).ToList();
                var newBillingPeak = newBillingRecentPoints.Count > 0
                    ? newBillingRecentPoints.Max(p => (double)p.Cost)
                    : 0;

                if (newBillingPeak < (double)LowCostThreshold) continue;

                var nbSubscriptionId = armIdToSubscription.GetValueOrDefault(armId, string.Empty);
                var nbThresholds = subToTenancy.GetValueOrDefault(nbSubscriptionId) ?? new TenancyThresholds(null, null);
                if ((decimal)newBillingPeak < (nbThresholds.MinDailyIncrease ?? DefaultMinDailyIncrease)) continue;

                var nbCompositeKey = $"{armId}\0{currency}";
                detectedKeys.Add(nbCompositeKey);

                var newBillingAvg = newBillingRecentPoints.Count > 0
                    ? newBillingRecentPoints.Average(p => (double)p.Cost)
                    : newBillingPeak;
                var newBillingStartDate = newBillingRecentPoints
                    .Where(p => (double)p.Cost >= (double)LowCostThreshold)
                    .Select(p => p.Date)
                    .DefaultIfEmpty(points[^1].Date)
                    .Min();
                var newBillingDetail = $"Resource has begun incurring charges: {newBillingAvg:F2} {currency}/day average " +
                                       $"(peak {newBillingPeak:F2} {currency}) with no prior billing history.";

                if (existingByKey.TryGetValue(nbCompositeKey, out var nbExisting))
                {
                    if (nbExisting.Status == AnomalyStatus.Resolved)
                    {
                        nbExisting.Status = AnomalyStatus.Active;
                        nbExisting.ResolvedAt = null;
                        nbExisting.AcknowledgedAt = null;
                        nbExisting.DetectedAt = DateTime.UtcNow;
                        nbExisting.Severity = AnomalySeverity.High;
                    }
                    nbExisting.AnomalyDailyAverage = (decimal)newBillingAvg;
                    nbExisting.BaselineDailyAverage = 0;
                    nbExisting.Detail = newBillingDetail;
                    nbExisting.AnomalyStartDate = newBillingStartDate;
                    toUpsert.Add(nbExisting);
                    updatedCount++;
                }
                else
                {
                    resourceLookup.TryGetValue(armId, out var nbResource);
                    var nbAnomaly = new CostAnomaly
                    {
                        Id = Guid.NewGuid(),
                        ResourceArmId = armId,
                        ResourceName = nbResource?.Name ?? ExtractNameFromArmId(armId),
                        ResourceType = ResourceTypeFriendlyNames.Map.TryGetValue(nbResource?.ArmResourceType ?? "", out var nbFriendly) ? nbFriendly : nbResource?.ArmResourceType ?? "Unknown",
                        ResourceGroup = nbResource?.ResourceGroup ?? "Unknown",
                        SubscriptionId = nbResource?.SubscriptionId ?? subIds[0],
                        SubscriptionName = nbResource?.SubscriptionName ?? "",
                        Severity = AnomalySeverity.High,
                        Status = AnomalyStatus.Active,
                        BaselineDailyAverage = 0,
                        AnomalyDailyAverage = (decimal)newBillingAvg,
                        Currency = currency,
                        Detail = newBillingDetail,
                        AnomalyStartDate = newBillingStartDate,
                        DetectedAt = DateTime.UtcNow,
                    };
                    toUpsert.Add(nbAnomaly);
                    newAnomalies.Add(nbAnomaly);
                    newCount++;
                }
                continue;
            }

            // Split into baseline and recent windows
            var baselineEnd = points[^1].Date.AddDays(-RecentWindowDays);
            var baseline = points.Where(p => p.Date <= baselineEnd).ToList();
            var recent = points.Where(p => p.Date > baselineEnd).ToList();

            if (baseline.Count < MinBaselineDays - RecentWindowDays || recent.Count == 0) continue;

            var baselineMean = baseline.Average(p => (double)p.Cost);
            var recentAvg = recent.Average(p => (double)p.Cost);
            var recentPeak = recent.Max(p => (double)p.Cost);

            // Skip if recent is not higher than baseline
            if (recentAvg <= baselineMean) continue;

            // Apply per-tenancy minimum thresholds as pre-filters
            var subscriptionId = armIdToSubscription.GetValueOrDefault(armId, string.Empty);
            var thresholds = subToTenancy.GetValueOrDefault(subscriptionId) ?? new TenancyThresholds(null, null);

            var absoluteIncrease = (decimal)(recentAvg - baselineMean);
            if (absoluteIncrease < (thresholds.MinDailyIncrease ?? DefaultMinDailyIncrease))
                continue;

            if (thresholds.MinPercentageIncrease.HasValue && baselineMean > 0.001)
            {
                var percentIncrease = (decimal)((recentAvg - baselineMean) / baselineMean);
                if (percentIncrease < thresholds.MinPercentageIncrease.Value)
                    continue;
            }

            var severity = ClassifySeverity(baselineMean, recentAvg, recentPeak, baseline.Select(p => (double)p.Cost));
            if (severity is null) continue;

            var compositeKey = $"{armId}\0{currency}";
            detectedKeys.Add(compositeKey);

            // Build detail string
            var percentIncreaseDisplay = baselineMean > 0.001
                ? (recentAvg - baselineMean) / baselineMean * 100
                : 0;
            var detail = $"Daily cost increased from {baselineMean:F2} to {recentAvg:F2} {currency} " +
                         $"({percentIncreaseDisplay:F0}% increase over the {baseline.Count}-day baseline average).";

            // Find anomaly start date (first recent day above baseline mean)
            var anomalyStartDate = recent
                .Where(p => (double)p.Cost > baselineMean)
                .Select(p => p.Date)
                .DefaultIfEmpty(recent[0].Date)
                .Min();

            if (existingByKey.TryGetValue(compositeKey, out var existing))
            {
                if (existing.Status == AnomalyStatus.Resolved)
                {
                    // Condition has returned after being resolved — reactivate the original record.
                    existing.Status = AnomalyStatus.Active;
                    existing.ResolvedAt = null;
                    existing.AcknowledgedAt = null;
                    existing.DetectedAt = DateTime.UtcNow;
                    existing.Severity = severity.Value;
                }
                else if (severity.Value < existing.Severity) // Lower enum = higher severity
                {
                    existing.Severity = severity.Value;
                }
                // Update cost data — preserve AcknowledgedAt for Acknowledged anomalies
                existing.AnomalyDailyAverage = (decimal)recentAvg;
                existing.BaselineDailyAverage = (decimal)baselineMean;
                existing.Detail = detail;
                existing.AnomalyStartDate = anomalyStartDate;
                toUpsert.Add(existing);
                updatedCount++;
            }
            else
            {
                // Look up resource metadata
                resourceLookup.TryGetValue(armId, out var resource);

                var anomaly = new CostAnomaly
                {
                    Id = Guid.NewGuid(),
                    ResourceArmId = armId,
                    ResourceName = resource?.Name ?? ExtractNameFromArmId(armId),
                    ResourceType = ResourceTypeFriendlyNames.Map.TryGetValue(resource?.ArmResourceType ?? "", out var friendly) ? friendly : resource?.ArmResourceType ?? "Unknown",
                    ResourceGroup = resource?.ResourceGroup ?? "Unknown",
                    SubscriptionId = resource?.SubscriptionId ?? subIds[0],
                    SubscriptionName = resource?.SubscriptionName ?? "",
                    Severity = severity.Value,
                    Status = AnomalyStatus.Active,
                    BaselineDailyAverage = (decimal)baselineMean,
                    AnomalyDailyAverage = (decimal)recentAvg,
                    Currency = currency,
                    Detail = detail,
                    AnomalyStartDate = anomalyStartDate,
                    DetectedAt = DateTime.UtcNow,
                };
                toUpsert.Add(anomaly);
                newAnomalies.Add(anomaly);
                newCount++;
            }
        }

        // 5. Auto-resolve Active/Acknowledged anomalies whose costs have normalised.
        //    Skip already-Resolved records — they are included in existingAnomalies for deduplication
        //    purposes only and must not be re-resolved.
        var resolvedAnomalies = existingAnomalies
            .Where(a => a.Status != AnomalyStatus.Resolved)
            .Where(a => !detectedKeys.Contains($"{a.ResourceArmId}\0{a.Currency}"))
            .ToList();
        var toResolve = resolvedAnomalies.Select(a => a.Id).ToList();

        if (toResolve.Count > 0)
            await repository.ResolveAsync(toResolve, ct);

        if (toUpsert.Count > 0)
            await repository.UpsertAsync(toUpsert, ct);

        foreach (var a in newAnomalies)
        {
            var orgId = subToOrgId.GetValueOrDefault(a.SubscriptionId);
            auditLogger.AnomalyRaised(a.Id, a.ResourceName, a.Severity.ToString(), orgId);
        }

        // Send alerts for new High-severity anomalies
        var highAnomalies = newAnomalies.Where(a => a.Severity == AnomalySeverity.High).ToList();
        if (highAnomalies.Count > 0)
        {
            await SendAnomalyAlertsAsync(highAnomalies, subToTenancyId, tenancyAlertRecipients, ct);
            await SendTeamsAlertsAsync(highAnomalies, subToTenancyId, tenancyAlertRecipients, tenancyTeamsWebhook, ct);
            await SendSlackAlertsAsync(highAnomalies, subToTenancyId, tenancyAlertRecipients, tenancySlackWebhook, ct);
        }

        // Send webhooks for all new anomalies and for resolved anomalies
        await SendWebhooksForNewAnomaliesAsync(newAnomalies, subToTenancyId, subToOrgId, ct);
        await SendWebhooksForResolvedAnomaliesAsync(resolvedAnomalies, subToTenancyId, subToOrgId, ct);

        // Dispatch through org-level alert rules.
        // The payload keys here feed the email templates and the Teams/Slack cards built by
        // AlertDispatcher, so they must cover every token those consumers look up — a missing
        // key silently renders as "Unknown"/"N/A" rather than failing.
        var dispatchAppBaseUrl = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;
        var dispatchArmToGuid = newAnomalies.Count > 0 || resolvedAnomalies.Count > 0
            ? await resourceRepository.GetIdsByArmIdsAsync(
                newAnomalies.Concat(resolvedAnomalies).Select(a => a.ResourceArmId).Distinct(), ct)
            : new Dictionary<string, Guid>();

        // Resource tags feed alert rules scoped by TagFilters; without them those rules never match.
        var dispatchArmToTags = newAnomalies.Count > 0 || resolvedAnomalies.Count > 0
            ? await resourceRepository.GetTagsByArmIdsAsync(
                newAnomalies.Concat(resolvedAnomalies).Select(a => a.ResourceArmId), ct)
            : new Dictionary<string, Dictionary<string, string>>();

        foreach (var anomaly in newAnomalies)
        {
            var orgId    = subToOrgId.GetValueOrDefault(anomaly.SubscriptionId);
            var tenancyId = subToTenancyId.GetValueOrDefault(anomaly.SubscriptionId);
            if (orgId == default) continue;

            var figures = await BuildAnomalyAlertFiguresAsync(anomaly, dispatchArmToGuid, dispatchAppBaseUrl, ct);
            tenancyAlertRecipients.TryGetValue(tenancyId, out var dispatchTenancyInfo);

            await alertDispatcher.DispatchAsync(new AlertEvent
            {
                OrganisationId    = orgId,
                EventType         = AlertEventType.AnomalyDetected,
                EntityId          = anomaly.Id.ToString(),
                EntityStateKey    = "detected",
                TenancyId         = tenancyId == default ? null : tenancyId,
                SubscriptionId    = anomaly.SubscriptionId,
                ResourceGroupName = anomaly.ResourceGroup,
                Tags              = dispatchArmToTags.GetValueOrDefault(anomaly.ResourceArmId),
                Payload           = new
                {
                    anomalyId         = anomaly.Id,
                    resourceName      = anomaly.ResourceName,
                    resourceType      = anomaly.ResourceType,
                    resourceGroup     = anomaly.ResourceGroup,
                    subscriptionId    = anomaly.SubscriptionId,
                    subscriptionName  = anomaly.SubscriptionName,
                    tenancyName       = dispatchTenancyInfo.Name ?? "Unknown",
                    severity          = anomaly.Severity.ToString(),
                    baselineDailyAvg  = anomaly.BaselineDailyAverage,
                    recentDailyAvg    = anomaly.AnomalyDailyAverage,
                    baselineAvg       = figures.BaselineAvg,
                    recentAvg         = figures.RecentAvg,
                    lastCompleteDay   = figures.LastCompleteDay,
                    changeDescription = figures.ChangeDescription,
                    currency          = anomaly.Currency,
                    detail            = anomaly.Detail,
                    detectedAt        = anomaly.DetectedAt.ToString("dd MMM yyyy HH:mm UTC"),
                    resourceUrl       = figures.ResourceUrl,
                },
            }, ct);
        }

        foreach (var anomaly in resolvedAnomalies)
        {
            var orgId    = subToOrgId.GetValueOrDefault(anomaly.SubscriptionId);
            var tenancyId = subToTenancyId.GetValueOrDefault(anomaly.SubscriptionId);
            if (orgId == default) continue;
            await alertDispatcher.DispatchAsync(new AlertEvent
            {
                OrganisationId    = orgId,
                EventType         = AlertEventType.AnomalyResolved,
                EntityId          = anomaly.Id.ToString(),
                EntityStateKey    = "resolved",
                TenancyId         = tenancyId == default ? null : tenancyId,
                SubscriptionId    = anomaly.SubscriptionId,
                ResourceGroupName = anomaly.ResourceGroup,
                Tags              = dispatchArmToTags.GetValueOrDefault(anomaly.ResourceArmId),
                Payload           = new
                {
                    anomalyId        = anomaly.Id,
                    resourceName     = anomaly.ResourceName,
                    resourceGroup    = anomaly.ResourceGroup,
                    subscriptionId   = anomaly.SubscriptionId,
                    subscriptionName = anomaly.SubscriptionName,
                    tenancyName      = tenancyAlertRecipients.TryGetValue(tenancyId, out var resolvedTenancyInfo)
                        ? resolvedTenancyInfo.Name
                        : "Unknown",
                    resolvedAt       = DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"),
                    resourceUrl      = !string.IsNullOrEmpty(dispatchAppBaseUrl)
                        && dispatchArmToGuid.TryGetValue(anomaly.ResourceArmId, out var resolvedResourceGuid)
                        ? $"{dispatchAppBaseUrl}/resources/{resolvedResourceGuid}"
                        : string.Empty,
                },
            }, ct);
        }

        logger.LogInformation(
            "CostAnomalyDetector: {New} new, {Updated} updated, {Resolved} resolved for {Subs} subscription(s)",
            newCount, updatedCount, toResolve.Count, subIds.Count);
    }

    /// <summary>
    /// Builds the human-readable figures for an anomaly notification.
    /// </summary>
    /// <remarks>
    /// The cost figures have to agree with one another: the change percentage is derived from
    /// the recent-window average, so that average — not a single day's cost — is what is shown
    /// next to it. The latest complete day is reported as its own figure, and deliberately
    /// excludes the current UTC day, whose Azure cost data is always partial and would read
    /// below the baseline even for a resource genuinely running above it.
    /// </remarks>
    private async Task<AnomalyAlertFigures> BuildAnomalyAlertFiguresAsync(
        CostAnomaly anomaly,
        IReadOnlyDictionary<string, Guid> armToGuid,
        string appBaseUrl,
        CancellationToken ct)
    {
        var lastCompleteDay = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

        var lastCostRow = await db.ResourceDailyCosts
            .AsNoTracking()
            .Where(c => c.ResourceArmId == anomaly.ResourceArmId
                     && c.Currency == anomaly.Currency
                     && c.Date <= lastCompleteDay)
            .OrderByDescending(c => c.Date)
            .Select(c => new { c.Cost, c.Date })
            .FirstOrDefaultAsync(ct);

        var lastCompleteDayCost = lastCostRow is not null
            ? $"{lastCostRow.Cost:N2} {anomaly.Currency} on {lastCostRow.Date:dd MMM}"
            : "No complete day of cost data yet";

        var changeDescription = anomaly.BaselineDailyAverage > 0
            ? $"{(anomaly.AnomalyDailyAverage - anomaly.BaselineDailyAverage) / anomaly.BaselineDailyAverage * 100:F0}% above baseline average"
            : "No prior billing history — new charges detected";

        // Deep-link to the resource page where we can resolve it; otherwise fall back to the
        // anomalies list so the notification still has somewhere useful to go.
        var resourceUrl = string.IsNullOrEmpty(appBaseUrl)
            ? string.Empty
            : armToGuid.TryGetValue(anomaly.ResourceArmId, out var resourceGuid)
                ? $"{appBaseUrl}/resources/{resourceGuid}"
                : $"{appBaseUrl}/anomalies";

        return new AnomalyAlertFigures(
            BaselineAvg:       $"{anomaly.BaselineDailyAverage:N2} {anomaly.Currency}/day",
            RecentAvg:         $"{anomaly.AnomalyDailyAverage:N2} {anomaly.Currency}/day (last {RecentWindowDays} days)",
            LastCompleteDay:   lastCompleteDayCost,
            ChangeDescription: changeDescription,
            ResourceUrl:       resourceUrl);
    }

    private async Task SendAnomalyAlertsAsync(
        List<CostAnomaly> anomalies,
        Dictionary<string, Guid> subToTenancyId,
        Dictionary<Guid, (string Name, IReadOnlyList<string> Recipients)> tenancyAlertRecipients,
        CancellationToken ct)
    {
        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
        {
            logger.LogDebug("No platform sender email configured; skipping anomaly alert emails");
            return;
        }

        var appBaseUrl = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;
        var armIds = anomalies.Select(a => a.ResourceArmId).Distinct();
        var armToGuid = await resourceRepository.GetIdsByArmIdsAsync(armIds, ct);

        foreach (var anomaly in anomalies)
        {
            if (!subToTenancyId.TryGetValue(anomaly.SubscriptionId, out var tenancyId)) continue;
            if (!tenancyAlertRecipients.TryGetValue(tenancyId, out var tenancyInfo)) continue;
            if (tenancyInfo.Recipients.Count == 0) continue;

            var figures = await BuildAnomalyAlertFiguresAsync(anomaly, armToGuid, appBaseUrl, ct);

            foreach (var recipient in tenancyInfo.Recipients)
            {
                try
                {
                    var body = EmailTemplateRenderer.Render("anomaly-alert.html", new Dictionary<string, string>
                    {
                        ["TenancyName"]       = tenancyInfo.Name,
                        ["ResourceName"]      = anomaly.ResourceName,
                        ["ResourceType"]      = anomaly.ResourceType,
                        ["ResourceGroup"]     = anomaly.ResourceGroup,
                        ["SubscriptionName"]  = anomaly.SubscriptionName,
                        ["BaselineAvg"]       = figures.BaselineAvg,
                        ["RecentAvg"]         = figures.RecentAvg,
                        ["LastCompleteDay"]   = figures.LastCompleteDay,
                        ["ChangeDescription"] = figures.ChangeDescription,
                        ["DetectedAt"]        = anomaly.DetectedAt.ToString("dd MMM yyyy HH:mm UTC"),
                        ["ResourceUrl"]       = figures.ResourceUrl,
                    });

                    await emailService.SendAsync(
                        fromAddress:       platformSettings.EmailSenderAddress,
                        fromDisplayName:   platformSettings.EmailSenderDisplayName ?? platformSettings.EmailSenderAddress,
                        toAddress:         recipient,
                        toDisplayName:     recipient,
                        subject:           $"Cost anomaly detected: {anomaly.ResourceName} ({tenancyInfo.Name})",
                        htmlBody:          body,
                        cancellationToken: ct);
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex,
                        "Failed to send anomaly alert email to {Recipient} for anomaly {AnomalyId}",
                        recipient, anomaly.Id);
                }
            }
        }
    }

    private async Task SendTeamsAlertsAsync(
        List<CostAnomaly> anomalies,
        Dictionary<string, Guid> subToTenancyId,
        Dictionary<Guid, (string Name, IReadOnlyList<string> Recipients)> tenancyAlertRecipients,
        Dictionary<Guid, string> tenancyTeamsWebhook,
        CancellationToken ct)
    {
        if (tenancyTeamsWebhook.Count == 0) return;

        var appBaseUrl = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;
        var armIds = anomalies.Select(a => a.ResourceArmId).Distinct();
        var armToGuid = await resourceRepository.GetIdsByArmIdsAsync(armIds, ct);

        foreach (var anomaly in anomalies)
        {
            if (!subToTenancyId.TryGetValue(anomaly.SubscriptionId, out var tenancyId)) continue;
            if (!tenancyTeamsWebhook.TryGetValue(tenancyId, out var webhookUrl)) continue;

            tenancyAlertRecipients.TryGetValue(tenancyId, out var tenancyInfo);
            var tenancyName = tenancyInfo.Name ?? string.Empty;

            var figures = await BuildAnomalyAlertFiguresAsync(anomaly, armToGuid, appBaseUrl, ct);

            await teamsNotificationService.SendAnomalyAlertAsync(
                webhookUrl, anomaly, tenancyName, figures, ct);
        }
    }

    private async Task SendSlackAlertsAsync(
        List<CostAnomaly> anomalies,
        Dictionary<string, Guid> subToTenancyId,
        Dictionary<Guid, (string Name, IReadOnlyList<string> Recipients)> tenancyAlertRecipients,
        Dictionary<Guid, string> tenancySlackWebhook,
        CancellationToken ct)
    {
        if (tenancySlackWebhook.Count == 0) return;

        var appBaseUrl = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;
        var armIds = anomalies.Select(a => a.ResourceArmId).Distinct();
        var armToGuid = await resourceRepository.GetIdsByArmIdsAsync(armIds, ct);

        foreach (var anomaly in anomalies)
        {
            if (!subToTenancyId.TryGetValue(anomaly.SubscriptionId, out var tenancyId)) continue;
            if (!tenancySlackWebhook.TryGetValue(tenancyId, out var webhookUrl)) continue;

            tenancyAlertRecipients.TryGetValue(tenancyId, out var tenancyInfo);
            var tenancyName = tenancyInfo.Name ?? string.Empty;

            var figures = await BuildAnomalyAlertFiguresAsync(anomaly, armToGuid, appBaseUrl, ct);

            await slackNotificationService.SendAnomalyAlertAsync(
                webhookUrl, anomaly, tenancyName, figures, ct);
        }
    }

    private async Task SendWebhooksForNewAnomaliesAsync(
        List<CostAnomaly> anomalies,
        Dictionary<string, Guid> subToTenancyId,
        Dictionary<string, Guid> subToOrgId,
        CancellationToken ct)
    {
        foreach (var anomaly in anomalies)
        {
            if (!subToTenancyId.TryGetValue(anomaly.SubscriptionId, out var tenancyId)) continue;
            var orgId = subToOrgId.GetValueOrDefault(anomaly.SubscriptionId);

            var payload = new
            {
                eventType  = "anomalyDetected",
                eventId    = Guid.NewGuid().ToString(),
                occurredAt = DateTime.UtcNow.ToString("o"),
                tenancyId  = tenancyId.ToString(),
                data = new
                {
                    anomalyId         = anomaly.Id.ToString(),
                    resourceName      = anomaly.ResourceName,
                    resourceType      = anomaly.ResourceType,
                    resourceGroup     = anomaly.ResourceGroup,
                    subscriptionName  = anomaly.SubscriptionName,
                    severity          = anomaly.Severity.ToString(),
                    baselineDailyAverage = anomaly.BaselineDailyAverage,
                    anomalyDailyAverage  = anomaly.AnomalyDailyAverage,
                    currency          = anomaly.Currency,
                    detail            = anomaly.Detail,
                    detectedAt        = anomaly.DetectedAt.ToString("o"),
                },
            };

            try
            {
                await webhookService.DispatchAsync(
                    tenancyId, WebhookEventType.AnomalyDetected, payload, orgId, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to dispatch AnomalyDetected webhook for anomaly {AnomalyId}", anomaly.Id);
            }
        }
    }

    private async Task SendWebhooksForResolvedAnomaliesAsync(
        List<CostAnomaly> resolved,
        Dictionary<string, Guid> subToTenancyId,
        Dictionary<string, Guid> subToOrgId,
        CancellationToken ct)
    {
        foreach (var anomaly in resolved)
        {
            if (!subToTenancyId.TryGetValue(anomaly.SubscriptionId, out var tenancyId)) continue;
            var orgId = subToOrgId.GetValueOrDefault(anomaly.SubscriptionId);

            var payload = new
            {
                eventType  = "anomalyResolved",
                eventId    = Guid.NewGuid().ToString(),
                occurredAt = DateTime.UtcNow.ToString("o"),
                tenancyId  = tenancyId.ToString(),
                data = new
                {
                    anomalyId        = anomaly.Id.ToString(),
                    resourceName     = anomaly.ResourceName,
                    resourceType     = anomaly.ResourceType,
                    resourceGroup    = anomaly.ResourceGroup,
                    subscriptionName = anomaly.SubscriptionName,
                    severity         = anomaly.Severity.ToString(),
                    resolvedAt       = DateTime.UtcNow.ToString("o"),
                },
            };

            try
            {
                await webhookService.DispatchAsync(
                    tenancyId, WebhookEventType.AnomalyResolved, payload, orgId, ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to dispatch AnomalyResolved webhook for anomaly {AnomalyId}", anomaly.Id);
            }
        }
    }

    private static AnomalySeverity? ClassifySeverity(
        double baselineMean, double recentAvg, double recentPeak, IEnumerable<double> baselineCosts)
    {
        var percentIncrease = baselineMean > 0.001
            ? (recentAvg - baselineMean) / baselineMean
            : recentPeak >= (double)LowCostThreshold ? double.MaxValue : 0;

        // For near-zero or zero-σ baselines, use percentage thresholds only
        var costs = baselineCosts.ToList();
        var stdDev = CalculateStdDev(costs, baselineMean);
        var usePercentageOnly = (decimal)baselineMean < LowCostThreshold || stdDev < 0.001;

        double sigmaDistance = 0;
        if (!usePercentageOnly)
            sigmaDistance = (recentAvg - baselineMean) / stdDev;

        if (sigmaDistance > HighSigma || percentIncrease > HighPercent)
            return AnomalySeverity.High;
        if (sigmaDistance > MediumSigma || percentIncrease > MediumPercent)
            return AnomalySeverity.Medium;
        if (sigmaDistance > LowSigma || percentIncrease > LowPercent)
            return AnomalySeverity.Low;

        return null;
    }

    private static double CalculateStdDev(List<double> values, double mean)
    {
        if (values.Count < 2) return 0;
        var sumSquares = values.Sum(v => (v - mean) * (v - mean));
        return Math.Sqrt(sumSquares / (values.Count - 1));
    }

    private static string ExtractNameFromArmId(string armId)
    {
        var lastSlash = armId.LastIndexOf('/');
        return lastSlash >= 0 && lastSlash < armId.Length - 1
            ? armId[(lastSlash + 1)..]
            : armId;
    }
}
