using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.CosmosDB;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;
using AzCosmosDbResource = Azure.ResourceManager.CosmosDB.CosmosDBAccountResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.documentdb/databaseaccounts</c> ARM resources with API kind,
/// consistency level, region count, and Azure Monitor metrics (RU consumption, storage).
///
/// Metrics are queried over a rolling lookback window at 1-hour granularity.
/// NormalizedRUConsumption and TotalRequestUnits are not meaningful for serverless accounts
/// that have no provisioned throughput; they are collected anyway and will be null if the
/// metric is absent from the Monitor response.
/// </summary>
public sealed class CosmosDbAccountEnricher(ILogger<CosmosDbAccountEnricher> logger) : IResourceEnricher
{
    // Standardised metric names written to ResourceMetricDataPoints.
    public const string MetricTotalRequestUnits      = "total_request_units";
    public const string MetricNormalizedRuConsumption = "normalized_ru_consumption";
    public const string MetricDataUsageGb            = "data_usage_gb";

    // Cosmos DB capability name strings that identify the API kind.
    private const string CapabilityMongo     = "EnableMongo";
    private const string CapabilityCassandra = "EnableCassandra";
    private const string CapabilityGremlin   = "EnableGremlin";
    private const string CapabilityTable     = "EnableTable";
    private const string CapabilityServerless = "EnableServerless";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.documentdb/databaseaccounts";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        string? apiKind = null;
        string? consistencyLevel = null;
        bool isServerless = false;
        int? regionCount = null;

        try
        {
            var resourceId = AzCosmosDbResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName);

            var accountResource = client.GetCosmosDBAccountResource(resourceId);
            var account = await accountResource.GetAsync(cancellationToken: cancellationToken);
            var data = account.Value.Data;

            var capabilityNames = data.Capabilities
                .Select(c => c.Name ?? string.Empty)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            isServerless = capabilityNames.Contains(CapabilityServerless);

            apiKind = capabilityNames.Contains(CapabilityMongo)     ? "MongoDB"
                    : capabilityNames.Contains(CapabilityCassandra)  ? "Cassandra"
                    : capabilityNames.Contains(CapabilityGremlin)    ? "Gremlin"
                    : capabilityNames.Contains(CapabilityTable)      ? "Table"
                    : "SQL";

            consistencyLevel = data.ConsistencyPolicy?.DefaultConsistencyLevel.ToString();
            regionCount = data.Locations.Count > 0 ? data.Locations.Count : null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "CosmosDbAccountEnricher: failed to retrieve account properties for {ResourceId}",
                context.ArmResourceId);
        }

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, logger, cancellationToken);

        return new CosmosDbAccountResource
        {
            Id                           = b.Id,
            SubscriptionId               = b.SubscriptionId,
            SubscriptionName             = b.SubscriptionName,
            ResourceGroup                = b.ResourceGroup,
            ResourceGroupId              = b.ResourceGroupId,
            Name                         = b.Name,
            ArmResourceType              = b.ArmResourceType,
            ResourceTypeFriendly         = b.ResourceTypeFriendly,
            Location                     = b.Location,
            ArmResourceId                = b.ArmResourceId,
            CollectedTags                = b.Tags,
            ApiKind                      = apiKind,
            ConsistencyLevel             = consistencyLevel,
            IsServerless                 = isServerless,
            GeoReplicationRegionCount    = regionCount,
            TotalRequestUnitsTotal       = scalars.RuTotal,
            NormalizedRuConsumptionAvg   = scalars.NormalizedRuAvg,
            NormalizedRuConsumptionMax   = scalars.NormalizedRuMax,
            DataUsageGbAvg               = scalars.DataUsageGbAvg,
            MetricsCollectedAt           = collectedAt,
            MetricDataPoints             = dataPoints,
        };
    }

    private static async Task<(CosmosScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, ILogger logger, CancellationToken ct)
    {
        var empty = new CosmosScalars(null, null, null, null);
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (empty, [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "TotalRequestUnits",
                    "NormalizedRUConsumption",
                    "DataUsage",
                ],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations =
                    {
                        MetricAggregationType.Total,
                        MetricAggregationType.Average,
                        MetricAggregationType.Maximum,
                    }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTotalRequestUnits,
                metrics, "TotalRequestUnits",
                total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNormalizedRuConsumption,
                metrics, "NormalizedRUConsumption",
                avg: v => v.Average, max: v => v.Maximum);

            // DataUsage is in bytes — convert to GB for storage on the model.
            AddDataPoints(dataPoints, context.ArmResourceId, MetricDataUsageGb,
                metrics, "DataUsage",
                avg: v => v.Average.HasValue ? v.Average.Value / (1024.0 * 1024 * 1024) : null);

            var scalars = new CosmosScalars(
                RuTotal           : MetricSeriesAggregates.PeriodTotal(metrics, "TotalRequestUnits"),
                NormalizedRuAvg   : MetricSeriesAggregates.PeriodAverage(metrics, "NormalizedRUConsumption"),
                NormalizedRuMax   : MetricSeriesAggregates.PeriodMax(metrics, "NormalizedRUConsumption"),
                DataUsageGbAvg    : MetricSeriesAggregates.PeriodAverage(
                                        metrics, "DataUsage",
                                        v => v.Average.HasValue ? v.Average.Value / (1024.0 * 1024 * 1024) : null));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "CosmosDbAccountEnricher: metrics query failed for {ResourceId}",
                context.ArmResourceId);
            return (empty, [], null);
        }
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg   = null,
        Func<MetricValue, double?>? max   = null,
        Func<MetricValue, double?>? total = null)
    {
        var series = metrics
            .FirstOrDefault(m => m.Name.Equals(azureMetricName, StringComparison.OrdinalIgnoreCase))
            ?.TimeSeries.FirstOrDefault()?.Values;

        if (series is null) return;

        foreach (var value in series)
        {
            points.Add(new ResourceMetricDataPoint
            {
                ResourceArmId = armResourceId,
                MetricName    = metricName,
                PeriodStart   = value.TimeStamp.UtcDateTime,
                PeriodEnd     = value.TimeStamp.UtcDateTime.Add(TimeSpan.FromHours(1)),
                Average       = avg?.Invoke(value),
                Maximum       = max?.Invoke(value),
                Total         = total?.Invoke(value),
            });
        }
    }

    private record CosmosScalars(
        double? RuTotal,
        double? NormalizedRuAvg,
        double? NormalizedRuMax,
        double? DataUsageGbAvg);
}
