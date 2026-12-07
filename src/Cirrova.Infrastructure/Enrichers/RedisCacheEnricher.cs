using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Redis;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzRedisResource = Azure.ResourceManager.Redis.RedisResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.cache/redis</c> ARM resources with SKU tier, size,
/// and Azure Monitor performance metrics (CPU %, memory %, operations/sec).
/// </summary>
public sealed class RedisCacheEnricher : IResourceEnricher
{
    public const string MetricCpuPercent        = "cpu_percent";
    public const string MetricUsedMemoryPercent = "used_memory_percent";
    public const string MetricOperationsPerSec  = "operations_per_sec";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.cache/redis";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var redisResource = client.GetRedisResource(
            AzRedisResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var redis = await redisResource.GetAsync(cancellationToken: cancellationToken);

        var sku = redis.Value.Data.Sku;
        var skuName = sku?.Name.ToString();
        var size = sku is not null ? $"{sku.Family}{sku.Capacity}" : null;

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new RedisCacheResource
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
            Sku                  = skuName,
            Size                 = size,
            CpuPercentAvg        = scalars.CpuAvg,
            CpuPercentP95        = scalars.CpuP95,
            CpuPercentMax        = scalars.CpuMax,
            UsedMemoryPercentAvg = scalars.MemAvg,
            UsedMemoryPercentP95 = scalars.MemP95,
            UsedMemoryPercentMax = scalars.MemMax,
            OperationsPerSecAvg  = scalars.OpsAvg,
            OperationsPerSecP95  = scalars.OpsP95,
            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(RedisScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new RedisScalars(null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "percentProcessorTime",
                    "usedmemorypercentage",
                    "operationsPerSecond",
                ],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Average, MetricAggregationType.Maximum, MetricAggregationType.Minimum, MetricAggregationType.Total }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                metrics, "percentProcessorTime",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricUsedMemoryPercent,
                metrics, "usedmemorypercentage",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricOperationsPerSec,
                metrics, "operationsPerSecond",
                avg: v => v.Average, max: v => v.Maximum);

            var scalars = new RedisScalars(
                CpuAvg: MetricSeriesAggregates.PeriodAverage(metrics, "percentProcessorTime"),
                CpuP95: MetricSeriesAggregates.PeriodP95(metrics, "percentProcessorTime"),
                CpuMax: MetricSeriesAggregates.PeriodMax(metrics, "percentProcessorTime"),
                MemAvg: MetricSeriesAggregates.PeriodAverage(metrics, "usedmemorypercentage"),
                MemP95: MetricSeriesAggregates.PeriodP95(metrics, "usedmemorypercentage"),
                MemMax: MetricSeriesAggregates.PeriodMax(metrics, "usedmemorypercentage"),
                OpsAvg: MetricSeriesAggregates.PeriodAverage(metrics, "operationsPerSecond"),
                OpsP95: MetricSeriesAggregates.PeriodP95(metrics, "operationsPerSecond"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new RedisScalars(null, null, null, null, null, null, null, null), [], null);
        }
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg = null,
        Func<MetricValue, double?>? max = null)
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
            });
        }
    }

    private record RedisScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvg, double? MemP95, double? MemMax,
        double? OpsAvg, double? OpsP95);
}
