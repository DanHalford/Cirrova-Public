using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Kusto;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzKustoClusterResource = Azure.ResourceManager.Kusto.KustoClusterResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.kusto/clusters</c> ARM resources with SKU tier,
/// operational state, and Azure Monitor performance metrics covering CPU,
/// ingestion pipeline health, query performance, and materialized view staleness.
/// </summary>
public sealed class KustoClusterEnricher : IResourceEnricher
{
    public const string MetricCpuPercent              = "cpu_percent";
    public const string MetricIngestionLatencySec     = "ingestion_latency_seconds";
    public const string MetricIngestionUtilization    = "ingestion_utilization";
    public const string MetricCacheUtilization        = "cache_utilization";
    public const string MetricQueryDurationMs         = "query_duration_ms";
    public const string MetricThrottledQueriesTotal   = "throttled_queries_total";
    public const string MetricMaterializedViewAgeMins = "materialized_view_age_minutes";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.kusto/clusters";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var clusterResource = client.GetKustoClusterResource(
            AzKustoClusterResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var cluster = await clusterResource.GetAsync(cancellationToken: cancellationToken);

        var sku   = cluster.Value.Data.Sku?.Name.ToString();
        var tier  = cluster.Value.Data.Sku?.Tier.ToString();
        var state = cluster.Value.Data.State?.ToString();

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.KustoClusterResource
        {
            Id                   = b.Id,
            SubscriptionId       = b.SubscriptionId,
            SubscriptionName     = b.SubscriptionName,
            ResourceGroup        = b.ResourceGroup,
            ResourceGroupId      = b.ResourceGroupId,
            Name                 = b.Name,
            ArmResourceType      = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location             = b.Location,
            ArmResourceId        = b.ArmResourceId,
            CollectedTags        = b.Tags,

            Sku   = sku,
            Tier  = tier,
            State = state,

            CpuPercentAvg = scalars.CpuAvg,
            CpuPercentP95 = scalars.CpuP95,
            CpuPercentMax = scalars.CpuMax,

            IngestionLatencySecAvg  = scalars.IngestLatAvg,
            IngestionLatencySecP95  = scalars.IngestLatP95,
            IngestionLatencySecMax  = scalars.IngestLatMax,
            IngestionUtilizationAvg = scalars.IngestUtilAvg,
            IngestionUtilizationMax = scalars.IngestUtilMax,

            CacheUtilizationAvg  = scalars.CacheAvg,
            CacheUtilizationMax  = scalars.CacheMax,
            QueryDurationMsAvg   = scalars.QueryAvg,
            QueryDurationMsP95   = scalars.QueryP95,
            QueryDurationMsMax   = scalars.QueryMax,
            ThrottledQueriesTotal = scalars.ThrottledTotal,

            MaterializedViewAgeMinsAvg = scalars.MvAgeAvg,
            MaterializedViewAgeMinsMax = scalars.MvAgeMax,

            MetricsCollectedAt = collectedAt,
            MetricDataPoints   = dataPoints,
        };
    }

    private static async Task<(KustoScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (KustoScalars.Empty, [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "cpu",
                    "IngestionLatencyInSeconds",
                    "IngestionUtilization",
                    "CacheUtilization",
                    "QueryDuration",
                    "TotalNumberOfThrottledQueries",
                    "MaterializedViewAgeMinutes",
                ],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations =
                    {
                        MetricAggregationType.Average,
                        MetricAggregationType.Maximum,
                        MetricAggregationType.Total,
                    }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                metrics, "cpu", avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricIngestionLatencySec,
                metrics, "IngestionLatencyInSeconds", avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricIngestionUtilization,
                metrics, "IngestionUtilization", avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCacheUtilization,
                metrics, "CacheUtilization", avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricQueryDurationMs,
                metrics, "QueryDuration", avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricThrottledQueriesTotal,
                metrics, "TotalNumberOfThrottledQueries", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricMaterializedViewAgeMins,
                metrics, "MaterializedViewAgeMinutes", avg: v => v.Average, max: v => v.Maximum);

            var scalars = new KustoScalars(
                CpuAvg:        MetricSeriesAggregates.PeriodAverage(metrics, "cpu"),
                CpuP95:        MetricSeriesAggregates.PeriodP95(metrics, "cpu"),
                CpuMax:        MetricSeriesAggregates.PeriodMax(metrics, "cpu"),
                IngestLatAvg:  MetricSeriesAggregates.PeriodAverage(metrics, "IngestionLatencyInSeconds"),
                IngestLatP95:  MetricSeriesAggregates.PeriodP95(metrics, "IngestionLatencyInSeconds"),
                IngestLatMax:  MetricSeriesAggregates.PeriodMax(metrics, "IngestionLatencyInSeconds"),
                IngestUtilAvg: MetricSeriesAggregates.PeriodAverage(metrics, "IngestionUtilization"),
                IngestUtilMax: MetricSeriesAggregates.PeriodMax(metrics, "IngestionUtilization"),
                CacheAvg:      MetricSeriesAggregates.PeriodAverage(metrics, "CacheUtilization"),
                CacheMax:      MetricSeriesAggregates.PeriodMax(metrics, "CacheUtilization"),
                QueryAvg:      MetricSeriesAggregates.PeriodAverage(metrics, "QueryDuration"),
                QueryP95:      MetricSeriesAggregates.PeriodP95(metrics, "QueryDuration"),
                QueryMax:      MetricSeriesAggregates.PeriodMax(metrics, "QueryDuration"),
                ThrottledTotal: MetricSeriesAggregates.PeriodTotal(metrics, "TotalNumberOfThrottledQueries"),
                MvAgeAvg:      MetricSeriesAggregates.PeriodAverage(metrics, "MaterializedViewAgeMinutes"),
                MvAgeMax:      MetricSeriesAggregates.PeriodMax(metrics, "MaterializedViewAgeMinutes"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (KustoScalars.Empty, [], null);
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

    private record KustoScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? IngestLatAvg, double? IngestLatP95, double? IngestLatMax,
        double? IngestUtilAvg, double? IngestUtilMax,
        double? CacheAvg, double? CacheMax,
        double? QueryAvg, double? QueryP95, double? QueryMax,
        double? ThrottledTotal,
        double? MvAgeAvg, double? MvAgeMax)
    {
        public static readonly KustoScalars Empty = new(
            null, null, null, null, null, null, null, null,
            null, null, null, null, null, null, null, null);
    }
}
