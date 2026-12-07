using Azure.Monitor.Query;
using Azure.ResourceManager;
using Azure.ResourceManager.CostManagement;
using Azure.ResourceManager.CostManagement.Models;
using Azure.ResourceManager.Resources;
using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;
using System.Collections.Generic;

namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// Orchestrates a full Azure snapshot collection run: discovers subscriptions, fetches
/// cost data, enriches ARM resources, and persists the results.
/// </summary>
public class AzureCollectionService(
    ISnapshotRunRepository snapshotRunRepository,
    IResourceRepository resourceRepository,
    IResourceMetricDataPointRepository metricDataPointRepository,
    ITenancyRepository tenancyRepository,
    IAzureLocationRepository locationRepository,
    ICredentialResolver credentialResolver,
    ResourceEnricherRegistry enricherRegistry,
    IRecommendationRepository recommendationRepository,
    IPostProcessingQueue postProcessingQueue,
    ICollectionQueue collectionQueue,
    IAuditLogger auditLogger,
    ILogger<AzureCollectionService> logger) : ICollectionService
{
    /// <inheritdoc />
    public async Task ExecuteAsync(CollectionRequest request, CancellationToken cancellationToken = default)
    {
        string? tenancyName = null;
        if (request.TenancyId.HasValue)
        {
            var tenancy = await tenancyRepository.GetByIdAsync(request.TenancyId.Value, cancellationToken);
            tenancyName = tenancy?.Name;
        }
        auditLogger.SnapshotRunStarted(request.RunId, request.TriggerSource.ToString(), tenancyName, request.OrganisationId);

        // 1. Load the run record and mark it as running
        var run = await snapshotRunRepository.GetByIdInternalAsync(request.RunId, cancellationToken)
            ?? throw new InvalidOperationException($"SnapshotRun '{request.RunId}' not found.");

        run.Status  = RunStatus.Running;
        run.RunType = request.RunType;
        await snapshotRunRepository.UpdateAsync(run, cancellationToken);
        logger.LogInformation("Run {RunId} marked as Running (type: {RunType})", run.Id, request.RunType);

        var totalResources        = 0;
        var totalCostRows         = 0;
        var totalUtilisationRows  = 0;
        var processedSubscriptionIds = new List<string>();

        // Resolve metrics window from run type once, so every enricher in this run uses
        // the same window without needing to inspect the run type themselves.
        var (metricsLookback, metricsGranularity) = ResolveMetricsWindow(request.RunType);

        // Location display names are fetched once per run (refreshed if older than 24 h)
        // and used to replace ARM location strings (e.g. "eastus") with human-readable
        // display names (e.g. "East US") before resources are persisted.
        var locationLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var locationsRefreshed = false;

        try
        {
            // 2. Determine which tenancies to process
            IReadOnlyList<AzureTenancy> tenancies;
            if (request.TenancyId.HasValue)
            {
                var tenancy = await tenancyRepository.GetByIdAsync(request.TenancyId.Value, cancellationToken);
                tenancies = tenancy is not null ? [tenancy] : [];
            }
            else if (request.OrganisationId.HasValue)
            {
                tenancies = await tenancyRepository.GetAllEnabledByOrgAsync(request.OrganisationId.Value, cancellationToken);
            }
            else
            {
                tenancies = await tenancyRepository.GetAllEnabledAsync(cancellationToken);
            }

            logger.LogInformation("Run {RunId} will process {TenancyCount} tenancy(s)", run.Id, tenancies.Count);

            // 3. Process each tenancy
            foreach (var tenancy in tenancies)
            {
                logger.LogInformation("Processing tenancy '{TenancyName}' ({TenancyId})", tenancy.Name, tenancy.Id);

                var activeCredential = tenancy.Credentials.FirstOrDefault(c => c.IsActive)
                    ?? throw new InvalidOperationException(
                        $"Tenancy '{tenancy.Name}' has no active credential.");

                var tokenCredential = (Azure.Core.TokenCredential)credentialResolver.Resolve(activeCredential);
                var armClient     = new ArmClient(tokenCredential);
                var metricsClient = new MetricsQueryClient(new Uri("https://management.azure.com"), tokenCredential);

                var enabledSubscriptions = await DiscoverSubscriptionsAsync(armClient, tenancy, cancellationToken);

                logger.LogInformation(
                    "Tenancy '{TenancyName}': {Count} enabled subscription(s) to process",
                    tenancy.Name, enabledSubscriptions.Count);

                // Refresh location display names once for the whole run using the first
                // ARM client and subscription we encounter.
                if (!locationsRefreshed && enabledSubscriptions.Count > 0)
                {
                    await RefreshLocationsIfStaleAsync(armClient, enabledSubscriptions[0].SubscriptionId, cancellationToken);
                    locationLookup = await locationRepository.GetDisplayNameLookupAsync(cancellationToken);
                    locationsRefreshed = true;
                    logger.LogInformation("Run {RunId}: location display names loaded ({Count} entries)", run.Id, locationLookup.Count);
                }

                foreach (var (subscriptionId, subscriptionName) in enabledSubscriptions)
                {
                    logger.LogInformation(
                        "Processing subscription {SubscriptionId} ('{SubscriptionName}')",
                        subscriptionId, subscriptionName);

                    processedSubscriptionIds.Add(subscriptionId);

                    string? subError              = null;
                    var subResourceCount          = 0;
                    var subCostRowCount           = 0;
                    var subUtilisationRowCount    = 0;

                    try
                    {
                        var armResources = await BuildArmResourceLookupAsync(armClient, subscriptionId, cancellationToken);
                        logger.LogInformation(
                            "Subscription {SubscriptionId}: {ArmCount} ARM resource(s) fetched",
                            subscriptionId, armResources.Count);

                        var costData = await FetchCostDataAsync(armClient, subscriptionId, request.CostWindowOffsetDays, cancellationToken);
                        subCostRowCount = costData.Values.Sum(v => v.DailyRows.Count);
                        logger.LogInformation(
                            "Subscription {SubscriptionId}: {CostRows} daily cost row(s) fetched across {ResourceCount} resource(s)",
                            subscriptionId, subCostRowCount, costData.Count);

                        // Persist the raw per-day cost rows before enrichment so they are
                        // saved even if enrichment fails for individual resources.
                        var dailyCosts = BuildDailyCostRows(run.Id, costData);
                        await resourceRepository.BulkUpsertDailyCostsAsync(dailyCosts, cancellationToken);
                        logger.LogInformation(
                            "Subscription {SubscriptionId}: {CostRows} daily cost row(s) persisted",
                            subscriptionId, dailyCosts.Count);

                        var batch = await BuildAndEnrichResourcesAsync(
                            armClient, metricsClient, subscriptionId, subscriptionName,
                            armResources, costData, locationLookup, metricsLookback, metricsGranularity,
                            cancellationToken);

                        subResourceCount = batch.Count;
                        logger.LogInformation(
                            "Subscription {SubscriptionId}: {ResourceCount} resource(s) enriched — persisting",
                            subscriptionId, subResourceCount);

                        ApplyExpiryTags(batch, tenancy.ExpiryTagName);

                        await resourceRepository.BulkUpsertAsync(batch, cancellationToken);

                        // Detect resources that were in the DB but not seen in this Azure snapshot.
                        // The union of ARM and cost-data IDs represents everything Azure reported.
                        var activeArmIds = armResources.Keys
                            .Concat(costData.Keys)
                            .ToHashSet(StringComparer.OrdinalIgnoreCase);

                        var deletedArmIds = await resourceRepository.MarkDeletedAsync(
                            subscriptionId, activeArmIds, cancellationToken);

                        if (deletedArmIds.Count > 0)
                        {
                            logger.LogInformation(
                                "Subscription {SubscriptionId}: {Count} deleted resource(s) marked — dismissing related insights as Implemented",
                                subscriptionId, deletedArmIds.Count);
                            await recommendationRepository.MarkImplementedForDeletedResourcesAsync(
                                deletedArmIds, cancellationToken);
                        }

                        var dataPoints = ExtractMetricDataPoints(batch);
                        subUtilisationRowCount = dataPoints.Count;

                        if (logger.IsEnabled(LogLevel.Debug))
                        {
                            foreach (var g in dataPoints.GroupBy(p => p.MetricName).OrderBy(g => g.Key))
                                logger.LogDebug(
                                    "Subscription {SubscriptionId}: {Count} in-memory data point(s) for metric '{Metric}'",
                                    subscriptionId, g.Count(), g.Key);
                        }

                        if (dataPoints.Count > 0)
                        {
                            await metricDataPointRepository.BulkUpsertAsync(dataPoints, cancellationToken);
                            logger.LogInformation(
                                "Subscription {SubscriptionId}: {DataPointCount} metric data point(s) persisted",
                                subscriptionId, dataPoints.Count);
                        }

                        logger.LogInformation(
                            "Subscription {SubscriptionId}: bulk insert complete",
                            subscriptionId);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex,
                            "Error processing subscription {SubscriptionId} ('{SubscriptionName}') in tenancy '{TenancyName}'",
                            subscriptionId, subscriptionName, tenancy.Name);
                        subError = ex.Message;
                    }

                    totalResources       += subResourceCount;
                    totalCostRows        += subCostRowCount;
                    totalUtilisationRows += subUtilisationRowCount;

                    // Persist per-subscription tracking row
                    var runSub = new SnapshotRunSubscription
                    {
                        Id               = Guid.NewGuid(),
                        SnapshotRunId    = run.Id,
                        SubscriptionId   = subscriptionId,
                        SubscriptionName = subscriptionName,
                        ResourcesCollected       = subResourceCount,
                        CostRowsCollected        = subCostRowCount,
                        UtilisationRowsCollected = subUtilisationRowCount,
                        CompletedAt              = DateTime.UtcNow,
                        ErrorMessage             = subError
                    };
                    await snapshotRunRepository.AddSubscriptionAsync(runSub, cancellationToken);
                }

            }

            // 4. Mark run as Processing and hand off to the post-processing worker
            run.Status                   = RunStatus.Processing;
            run.ResourcesCollected       = totalResources;
            run.CostRowsCollected        = totalCostRows;
            run.UtilisationRowsCollected = totalUtilisationRows;
            await snapshotRunRepository.UpdateAsync(run, cancellationToken);

            await postProcessingQueue.EnqueueAsync(new PostProcessingRequest
            {
                RunId                  = run.Id,
                OrganisationId         = request.OrganisationId,
                SubscriptionIds        = processedSubscriptionIds,
                ResourcesCollected     = totalResources,
                CostRowsCollected      = totalCostRows,
                UtilisationRowsCollected = totalUtilisationRows
            }, cancellationToken);

            logger.LogInformation(
                "Run {RunId} collection complete — {SubscriptionCount} subscription(s) queued for post-processing",
                run.Id, processedSubscriptionIds.Count);
        }
        catch (Exception ex)
        {
            auditLogger.SnapshotRunFailed(run.Id, ex.Message, request.OrganisationId);
            run.Status       = RunStatus.Failed;
            run.CompletedAt  = DateTime.UtcNow;
            run.ErrorMessage = ex.Message;

            // Wrap separately so a save failure here doesn't mask the original exception
            try
            {
                await snapshotRunRepository.UpdateAsync(run, cancellationToken);
                logger.LogInformation("Run {RunId} marked as Failed in database", run.Id);
            }
            catch (Exception saveEx)
            {
                logger.LogError(saveEx,
                    "Failed to persist Failed status for run {RunId} — run may appear stuck as Running",
                    run.Id);
            }

            throw;
        }
    }

    // -------------------------------------------------------------------------
    // Metric data point extraction
    // -------------------------------------------------------------------------

    private static List<ResourceMetricDataPoint> ExtractMetricDataPoints(
        IEnumerable<AzureResourceBase> resources)
    {
        var dataPoints = new List<ResourceMetricDataPoint>();

        foreach (var resource in resources)
        {
            if (resource is not IHasMetrics metricsResource) continue;
            if (!metricsResource.MetricsCollectedAt.HasValue) continue;

            dataPoints.AddRange(metricsResource.GetMetricDataPoints());
        }

        return dataPoints;
    }

    // -------------------------------------------------------------------------
    // Subscription enumeration
    // -------------------------------------------------------------------------

    private async Task<IReadOnlyList<(string SubscriptionId, string Name)>> DiscoverSubscriptionsAsync(
        ArmClient armClient, AzureTenancy tenancy, CancellationToken ct)
    {
        var all     = new List<(string SubscriptionId, string Name)>();
        var enabled = new List<(string SubscriptionId, string Name)>();

        await foreach (var sub in armClient.GetSubscriptions().GetAllAsync(ct))
        {
            if (sub.Data.State != Azure.ResourceManager.Resources.Models.SubscriptionState.Enabled)
            {
                logger.LogDebug("Skipping non-enabled Azure subscription {SubId} (state: {State})",
                    sub.Data.SubscriptionId, sub.Data.State);
                continue;
            }

            var subId   = sub.Data.SubscriptionId;
            var subName = sub.Data.DisplayName ?? subId;

            logger.LogDebug("Discovered subscription {SubId} ('{SubName}') in tenancy '{TenancyName}'",
                subId, subName, tenancy.Name);

            all.Add((subId, subName));

            var localSub = tenancy.Subscriptions?.FirstOrDefault(s => s.SubscriptionId == subId);
            if (localSub is { IsEnabled: false })
            {
                logger.LogInformation("Skipping disabled subscription {SubId} ('{SubName}')", subId, subName);
                continue;
            }

            enabled.Add((subId, subName));
        }

        logger.LogInformation(
            "Tenancy '{TenancyName}': {Total} Azure subscription(s) visible, {Enabled} enabled",
            tenancy.Name, all.Count, enabled.Count);

        // Persist the full discovery list (new subs inserted, LastSeenAt bumped for existing)
        await tenancyRepository.UpsertSubscriptionsAsync(tenancy.Id, all, ct);

        return enabled;
    }

    // -------------------------------------------------------------------------
    // ARM resource lookup
    // -------------------------------------------------------------------------

    private async Task<Dictionary<string, GenericResourceData>> BuildArmResourceLookupAsync(
        ArmClient armClient, string subscriptionId, CancellationToken ct)
    {
        var lookup = new Dictionary<string, GenericResourceData>(StringComparer.OrdinalIgnoreCase);

        var subscriptionResource = armClient.GetSubscriptionResource(
            SubscriptionResource.CreateResourceIdentifier(subscriptionId));

        await foreach (var resource in subscriptionResource.GetGenericResourcesAsync(cancellationToken: ct))
        {
            var key = NormaliseResourceId(resource.Id?.ToString() ?? string.Empty);
            if (!string.IsNullOrEmpty(key))
                lookup[key] = resource.Data;
        }

        return lookup;
    }

    // -------------------------------------------------------------------------
    // Cost data fetch
    // -------------------------------------------------------------------------

    // Raw cost data: normalised resource ID → (per-day rows, currency, resource type)
    private record DailyCostEntry(List<(DateOnly Date, decimal Cost)> DailyRows, string Currency, string? ResourceType);

    private async Task<Dictionary<string, DailyCostEntry>> FetchCostDataAsync(
        ArmClient armClient, string subscriptionId, int costWindowOffsetDays, CancellationToken ct)
    {
        const int maxAttempts = 3;
        var attempt = 0;

        while (true)
        {
        attempt++;
        try
        {
            // Use a rolling 30-day window so data is always available regardless of
            // where we are in the calendar month (MonthToDate has no data at month start
            // due to Azure's ~24–48 h cost processing lag). An offset shifts the window
            // into the past for multi-window initial-ingestion runs (e.g. days 30–60, 60–90).
            var windowEnd   = DateTimeOffset.UtcNow.Date.AddDays(-costWindowOffsetDays);
            var windowStart = windowEnd.AddDays(-30);

            var queryDefinition = new QueryDefinition(
                ExportType.Usage,
                TimeframeType.Custom,
                new QueryDataset
                {
                    Granularity = GranularityType.Daily,
                    Aggregation =
                    {
                        ["totalCost"] = new QueryAggregation("Cost", FunctionType.Sum)
                    },
                    Grouping =
                    {
                        new QueryGrouping(QueryColumnType.Dimension, "ResourceId"),
                        new QueryGrouping(QueryColumnType.Dimension, "ResourceType")
                    }
                })
            {
                TimePeriod = new QueryTimePeriod(windowStart, windowEnd)
            };

            var scopeId  = SubscriptionResource.CreateResourceIdentifier(subscriptionId);
            var response = await armClient.UsageQueryAsync(scopeId, queryDefinition, ct);
            var result   = response.Value;

            var columns         = result.Columns.ToList();
            var costIdx         = columns.FindIndex(c => string.Equals(c.Name, "Cost",         StringComparison.OrdinalIgnoreCase));
            var resourceIdx     = columns.FindIndex(c => string.Equals(c.Name, "ResourceId",   StringComparison.OrdinalIgnoreCase));
            var resourceTypeIdx = columns.FindIndex(c => string.Equals(c.Name, "ResourceType", StringComparison.OrdinalIgnoreCase));
            var currencyIdx     = columns.FindIndex(c => string.Equals(c.Name, "Currency",     StringComparison.OrdinalIgnoreCase));
            // Azure Cost Management returns daily rows with a "UsageDate" column (yyyyMMdd integer)
            var dateIdx         = columns.FindIndex(c => string.Equals(c.Name, "UsageDate",    StringComparison.OrdinalIgnoreCase)
                                                      || string.Equals(c.Name, "Date",         StringComparison.OrdinalIgnoreCase));

            if (costIdx < 0 || resourceIdx < 0)
            {
                logger.LogWarning("Cost Management response for {SubId} missing expected columns", subscriptionId);
                return [];
            }

            var result2 = new Dictionary<string, DailyCostEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (var row in result.Rows)
            {
                var rowList = row.ToList();
                if (rowList.Count <= Math.Max(costIdx, resourceIdx)) continue;

                var rawId = GetJsonString(rowList[resourceIdx]) ?? string.Empty;
                var key   = NormaliseResourceId(rawId);
                if (string.IsNullOrEmpty(key)) continue;

                if (!decimal.TryParse(rowList[costIdx]?.ToString(), out var cost)) continue;

                var currency = currencyIdx >= 0 && rowList.Count > currencyIdx
                    ? GetJsonString(rowList[currencyIdx]) ?? "USD"
                    : "USD";

                var resourceType = resourceTypeIdx >= 0 && rowList.Count > resourceTypeIdx
                    ? GetJsonString(rowList[resourceTypeIdx])?.ToLowerInvariant()
                    : null;

                // Parse UsageDate: Azure returns it as an integer in yyyyMMdd format
                var date = DateOnly.FromDateTime(DateTime.UtcNow.Date); // fallback to today
                if (dateIdx >= 0 && rowList.Count > dateIdx)
                {
                    var raw = rowList[dateIdx]?.ToString() ?? string.Empty;
                    if (raw.Length == 8 && int.TryParse(raw, out var yyyymmdd))
                    {
                        date = new DateOnly(yyyymmdd / 10000, (yyyymmdd / 100) % 100, yyyymmdd % 100);
                    }
                    else if (DateTime.TryParse(raw, out var dt))
                    {
                        date = DateOnly.FromDateTime(dt);
                    }
                }

                if (!result2.TryGetValue(key, out var entry))
                {
                    entry = new DailyCostEntry([], currency, resourceType);
                    result2[key] = entry;
                }

                entry.DailyRows.Add((date, cost));
            }

            return result2;
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 400 && ex.ErrorCode == "BadRequest" && ex.Message.Contains("is not supported"))
        {
            logger.LogInformation(
                "Cost data not available for subscription {SubscriptionId} — offer type not supported by Cost Management API",
                subscriptionId);
            return [];
        }
        catch (Azure.RequestFailedException ex) when (ex.Status == 429 && attempt < maxAttempts)
        {
            // Honour the Retry-After value from the Cost Management rate-limit headers.
            var retryAfterSeconds = 30;
            if (ex.GetRawResponse() is { } raw &&
                raw.Headers.TryGetValue("x-ms-ratelimit-microsoft.costmanagement-clienttype-retry-after", out var retryHeader) &&
                int.TryParse(retryHeader, out var parsed))
            {
                retryAfterSeconds = Math.Clamp(parsed, 5, 120);
            }

            logger.LogWarning(
                "Cost Management rate-limited for subscription {SubscriptionId} (attempt {Attempt}/{Max}) — retrying in {Delay}s",
                subscriptionId, attempt, maxAttempts, retryAfterSeconds);

            await Task.Delay(TimeSpan.FromSeconds(retryAfterSeconds), ct);
            continue;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Failed to fetch cost data for subscription {SubscriptionId} — continuing without cost data",
                subscriptionId);
            return [];
        }
        } // end retry loop
    }

    /// <summary>
    /// Converts the raw cost dictionary into <see cref="ResourceDailyCost"/> entities
    /// ready for bulk insert.
    /// </summary>
    private static List<ResourceDailyCost> BuildDailyCostRows(
        Guid snapshotRunId,
        Dictionary<string, DailyCostEntry> costData)
    {
        var rows = new List<ResourceDailyCost>();
        foreach (var (armId, entry) in costData)
        {
            foreach (var (date, cost) in entry.DailyRows)
            {
                rows.Add(new ResourceDailyCost
                {
                    ResourceArmId       = armId,
                    Date                = date,
                    Cost                = cost,
                    Currency            = entry.Currency,
                    LastUpdatedByRunId  = snapshotRunId
                });
            }
        }
        return rows;
    }

    // -------------------------------------------------------------------------
    // Resource enrichment
    // -------------------------------------------------------------------------

    private async Task<List<AzureResourceBase>> BuildAndEnrichResourcesAsync(
        ArmClient armClient,
        MetricsQueryClient metricsClient,
        string subscriptionId,
        string subscriptionName,
        Dictionary<string, GenericResourceData> armLookup,
        Dictionary<string, DailyCostEntry> costData,
        IReadOnlyDictionary<string, string> locationLookup,
        TimeSpan metricsLookback,
        TimeSpan metricsGranularity,
        CancellationToken ct)
    {
        var batch        = new List<AzureResourceBase>();
        var processedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (normId, entry) in costData)
        {
            processedIds.Add(normId);
            armLookup.TryGetValue(normId, out var armData);
            var ctx      = BuildEnrichmentContext(subscriptionId, subscriptionName, normId, armData, locationLookup, metricsClient, metricsLookback, metricsGranularity, entry.ResourceType);
            if (string.IsNullOrEmpty(ctx.ResourceGroupName)) continue;
            var resource = await enricherRegistry.EnrichAsync(armClient, ctx, ct);
            batch.Add(resource);
        }

        foreach (var (normId, armData) in armLookup)
        {
            if (processedIds.Contains(normId)) continue;
            var ctx      = BuildEnrichmentContext(subscriptionId, subscriptionName, normId, armData, locationLookup, metricsClient, metricsLookback, metricsGranularity);
            if (string.IsNullOrEmpty(ctx.ResourceGroupName)) continue;
            var resource = await enricherRegistry.EnrichAsync(armClient, ctx, ct);
            batch.Add(resource);
        }

        return batch;
    }

    private static ResourceEnrichmentContext BuildEnrichmentContext(
        string subscriptionId,
        string subscriptionName,
        string normalisedResourceId,
        GenericResourceData? armData,
        IReadOnlyDictionary<string, string> locationLookup,
        MetricsQueryClient? metricsClient = null,
        TimeSpan? metricsLookback = null,
        TimeSpan? metricsGranularity = null,
        string? knownResourceType = null)
    {
        string resourceGroup, resourceGroupId, resourceName, armResourceType, location;
        IReadOnlyDictionary<string, string>? tags;

        if (armData is not null)
        {
            resourceGroup   = armData.Id?.ResourceGroupName ?? ParseResourceGroup(normalisedResourceId);
            resourceGroupId = BuildResourceGroupId(subscriptionId, resourceGroup);
            // armData.Name for child resources (e.g. SQL databases) is returned by ARM in
            // "{parent}/{child}" format. Always take the leaf segment so enrichers receive
            // just the resource name they can pass to CreateResourceIdentifier.
            var rawName  = armData.Name ?? ParseResourceName(normalisedResourceId);
            resourceName = rawName.Contains('/')
                ? rawName[(rawName.LastIndexOf('/') + 1)..]
                : rawName;
            armResourceType = armData.ResourceType.ToString().ToLowerInvariant();
            var armLocation = armData.Location.ToString();
            location        = locationLookup.TryGetValue(armLocation, out var displayName)
                                ? displayName
                                : armLocation;
            tags            = armData.Tags is { Count: > 0 }
                                ? new Dictionary<string, string>(armData.Tags)
                                : null;
        }
        else
        {
            resourceGroup   = ParseResourceGroup(normalisedResourceId);
            resourceGroupId = BuildResourceGroupId(subscriptionId, resourceGroup);
            resourceName    = ParseResourceName(normalisedResourceId);
            armResourceType = !string.IsNullOrEmpty(knownResourceType)
                                ? knownResourceType
                                : ParseResourceType(normalisedResourceId);
            location        = string.Empty;
            tags            = null;
        }

        return new ResourceEnrichmentContext
        {
            SubscriptionId       = subscriptionId,
            SubscriptionName     = subscriptionName,
            ResourceGroupName    = resourceGroup,
            ResourceGroupId      = resourceGroupId,
            ResourceName         = resourceName,
            ArmResourceType      = armResourceType,
            ResourceTypeFriendly = BuildFriendlyType(armResourceType),
            Location             = location,
            ArmResourceId        = normalisedResourceId,
            Tags                 = tags,
            MetricsClient        = metricsClient,
            MetricsLookback      = metricsLookback    ?? TimeSpan.FromHours(24),
            MetricsGranularity   = metricsGranularity ?? TimeSpan.FromHours(1)
        };
    }

    // -------------------------------------------------------------------------
    // Expiry tag parsing
    // -------------------------------------------------------------------------

    /// <summary>
    /// Reads the tenancy's configured expiry tag from each resource's tag bag and sets
    /// <see cref="AzureResourceBase.ExpiresAt"/> or <see cref="AzureResourceBase.ExpiryTagInvalid"/>
    /// accordingly.  When <paramref name="expiryTagName"/> is null or empty the feature is
    /// disabled and any previously stored expiry data is cleared.
    /// </summary>
    private static void ApplyExpiryTags(List<AzureResourceBase> batch, string? expiryTagName)
    {
        if (string.IsNullOrWhiteSpace(expiryTagName))
        {
            foreach (var resource in batch)
            {
                resource.ExpiresAt        = null;
                resource.ExpiryTagInvalid = false;
            }
            return;
        }

        foreach (var resource in batch)
        {
            resource.ExpiresAt        = null;
            resource.ExpiryTagInvalid = false;

            var tagValue = resource.CollectedTags?
                .FirstOrDefault(t => string.Equals(t.Key, expiryTagName, StringComparison.OrdinalIgnoreCase))
                .Value;
            if (string.IsNullOrWhiteSpace(tagValue))
                continue;

            var trimmed = tagValue.Trim();

            // Sentinel values that explicitly mark a resource as permanent — leave ExpiresAt null, not invalid
            if (trimmed.Equals("never",     StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("permanent", StringComparison.OrdinalIgnoreCase) ||
                trimmed.Equals("none",      StringComparison.OrdinalIgnoreCase))
                continue;

            // Prefer explicit yyyy-MM-dd to avoid locale-dependent interpretation
            if (DateOnly.TryParseExact(trimmed, "yyyy-MM-dd",
                    System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,
                    out var dateOnly))
            {
                resource.ExpiresAt = dateOnly.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            }
            else if (DateTime.TryParse(trimmed, System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.RoundtripKind | System.Globalization.DateTimeStyles.AssumeUniversal,
                    out var dt))
            {
                resource.ExpiresAt = dt.ToUniversalTime();
            }
            else
            {
                resource.ExpiryTagInvalid = true;
            }
        }
    }

    // -------------------------------------------------------------------------
    // Location display name refresh
    // -------------------------------------------------------------------------

    /// <summary>
    /// Calls the Azure Locations API for the given subscription and persists the results
    /// only if the cached data is absent or older than 24 hours.
    /// </summary>
    private async Task RefreshLocationsIfStaleAsync(
        ArmClient armClient, string subscriptionId, CancellationToken ct)
    {
        try
        {
            var lastRefreshed = await locationRepository.GetLastRefreshedAtAsync(ct);
            if (lastRefreshed.HasValue && (DateTime.UtcNow - lastRefreshed.Value).TotalHours < 24)
            {
                logger.LogDebug("Location display names are fresh (last refreshed {LastRefreshed:u}); skipping fetch", lastRefreshed.Value);
                return;
            }

            logger.LogInformation("Refreshing Azure location display names from subscription {SubscriptionId}", subscriptionId);

            var subscriptionResource = armClient.GetSubscriptionResource(
                SubscriptionResource.CreateResourceIdentifier(subscriptionId));

            var locations = new List<(string Name, string DisplayName, string? RegionalDisplayName)>();
            await foreach (var loc in subscriptionResource.GetLocationsAsync(cancellationToken: ct))
            {
                if (!string.IsNullOrEmpty(loc.Name) && !string.IsNullOrEmpty(loc.DisplayName))
                    locations.Add((loc.Name!, loc.DisplayName!, loc.RegionalDisplayName));
            }

            if (locations.Count > 0)
            {
                await locationRepository.UpsertAsync(locations, ct);
                logger.LogInformation("Stored {Count} Azure location display name(s)", locations.Count);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to refresh Azure location display names — will use ARM location strings as fallback");
        }
    }

    // -------------------------------------------------------------------------
    // Resource ID parsing helpers
    // -------------------------------------------------------------------------

    private static string NormaliseResourceId(string resourceId)
        => resourceId.ToLowerInvariant().TrimEnd('/');

    private static string ParseResourceGroup(string normId)
    {
        var parts = normId.Split('/');
        var rgIdx = Array.FindIndex(parts, p => p.Equals("resourcegroups", StringComparison.OrdinalIgnoreCase));
        return rgIdx >= 0 && rgIdx + 1 < parts.Length ? parts[rgIdx + 1] : string.Empty;
    }

    private static string ParseResourceName(string normId)
    {
        var trimmed   = normId.TrimEnd('/');
        var lastSlash = trimmed.LastIndexOf('/');
        return lastSlash >= 0 ? trimmed[(lastSlash + 1)..] : trimmed;
    }

    /// <summary>
    /// Derives the ARM resource type from a normalised resource ID by reading the type
    /// segments that alternate with name segments after the provider namespace.
    /// e.g. "…/providers/microsoft.sql/servers/{s}/databases/{d}" → "microsoft.sql/servers/databases"
    /// Used only as a fallback when the Cost Management response omits the ResourceType column.
    /// </summary>
    private static string ParseResourceType(string normId)
    {
        var parts   = normId.Split('/');
        var provIdx = Array.FindIndex(parts, p => p.Equals("providers", StringComparison.OrdinalIgnoreCase));
        if (provIdx < 0 || provIdx + 2 >= parts.Length)
            return string.Empty;

        // Collect namespace + every type segment (skipping interleaved name segments).
        var typeSegments = new List<string> { parts[provIdx + 1] };
        for (var i = provIdx + 2; i < parts.Length; i += 2)
            typeSegments.Add(parts[i]);

        return string.Join('/', typeSegments);
    }

    private static string BuildResourceGroupId(string subscriptionId, string resourceGroup)
        => $"/subscriptions/{subscriptionId}/resourcegroups/{resourceGroup.ToLowerInvariant()}";

    private static string BuildFriendlyType(string armResourceType)
    {
        if (ResourceTypeFriendlyNames.Map.TryGetValue(armResourceType, out var friendly))
            return friendly;

        // Fallback for types not in the lookup: capitalise the last path segment
        // (e.g. "microsoft.foo/unknownwidgets" → "Unknownwidgets").
        var lastSlash = armResourceType.LastIndexOf('/');
        var typePart  = lastSlash >= 0 ? armResourceType[(lastSlash + 1)..] : armResourceType;
        if (typePart.Length == 0) return armResourceType;
        return char.ToUpperInvariant(typePart[0]) + typePart[1..];
    }

    // -------------------------------------------------------------------------
    // Run-type helpers
    // -------------------------------------------------------------------------

    private static (TimeSpan Lookback, TimeSpan Granularity) ResolveMetricsWindow(Cirrova.Core.Enums.RunType runType)
        => runType switch
        {
            Cirrova.Core.Enums.RunType.DeepHistory => (TimeSpan.FromDays(30), TimeSpan.FromHours(1)),
            _                                      => (TimeSpan.FromHours(24), TimeSpan.FromHours(1))
        };

    /// <summary>
    /// Extracts a plain string value from a <see cref="BinaryData"/> cost-query cell.
    /// The Cost Management API returns cells as raw JSON, so string values are wrapped
    /// in double-quote characters that must be stripped before use.
    /// </summary>
    private static string? GetJsonString(BinaryData? cell)
    {
        if (cell is null) return null;
        var raw = cell.ToString();
        return raw.Length >= 2 && raw[0] == '"' && raw[^1] == '"'
            ? raw[1..^1]
            : raw;
    }
}
