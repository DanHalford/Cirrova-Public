using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.AppService;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzAppServicePlanResource = Azure.ResourceManager.AppService.AppServicePlanResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.web/serverfarms</c> ARM resources with OS type, pricing tier,
/// and Azure Monitor performance metrics.
///
/// Metrics are queried over a rolling 24-hour window at 1-hour granularity, producing
/// one <see cref="ResourceMetricDataPoint"/> per metric per hour for time-series graphing.
/// Current-state scalar fields are derived from the most recent non-null hourly bucket.
/// </summary>
public sealed class AppServicePlanEnricher : IResourceEnricher
{
    // Standardised metric names written to ResourceMetricDataPoints.
    public const string MetricCpuPercent      = "cpu_percent";
    public const string MetricMemoryPercent   = "memory_percent";
    public const string MetricDataInMb        = "data_in_mb";
    public const string MetricDataOutMb       = "data_out_mb";
    public const string MetricHttpQueueLength = "http_queue_length";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.web/serverfarms";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var planResource = client.GetAppServicePlanResource(
            AzAppServicePlanResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var plan = await planResource.GetAsync(cancellationToken: cancellationToken);

        var os = plan.Value.Data.Kind?.Contains("linux", StringComparison.OrdinalIgnoreCase) == true
            ? "Linux"
            : "Windows";

        var tier    = plan.Value.Data.Sku?.Tier;
        var skuName = plan.Value.Data.Sku?.Name;
        string? pricingTier = (tier is not null && skuName is not null) ? $"{tier} ({skuName})"
                            : tier ?? skuName;

        var numberOfApps = plan.Value.Data.NumberOfSites;

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.AppServicePlanResource
        {
            Id               = b.Id,

            SubscriptionId   = b.SubscriptionId,
            SubscriptionName = b.SubscriptionName,
            ResourceGroup    = b.ResourceGroup,
            ResourceGroupId  = b.ResourceGroupId,
            Name             = b.Name,
            ArmResourceType  = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location         = b.Location,
            ArmResourceId    = b.ArmResourceId,
            CollectedTags    = b.Tags,
            Os               = os,
            PricingTier      = pricingTier,
            NumberOfApps     = numberOfApps,
            CpuPercentAvg        = scalars.CpuAvg,
            CpuPercentP95        = scalars.CpuP95,
            CpuPercentMax        = scalars.CpuMax,
            MemoryPercentAvg     = scalars.MemAvg,
            MemoryPercentP95     = scalars.MemP95,
            MemoryPercentMax     = scalars.MemMax,
            DataInMbTotal        = scalars.DataInMb,
            DataOutMbTotal       = scalars.DataOutMb,
            HttpQueueLengthAvg   = scalars.HttpQueueAvg,
            HttpQueueLengthP95   = scalars.HttpQueueP95,
            HttpQueueLengthMax   = scalars.HttpQueueMax,
            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(PlanScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new PlanScalars(null, null, null, null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["CpuPercentage", "MemoryPercentage", "BytesReceived", "BytesSent", "HttpQueueLength"],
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
                metrics, "CpuPercentage",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricMemoryPercent,
                metrics, "MemoryPercentage",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDataInMb,
                metrics, "BytesReceived",
                total: v => BytesToMb(v.Total));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDataOutMb,
                metrics, "BytesSent",
                total: v => BytesToMb(v.Total));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricHttpQueueLength,
                metrics, "HttpQueueLength",
                avg: v => v.Average, max: v => v.Maximum);

            var scalars = new PlanScalars(
                CpuAvg          : MetricSeriesAggregates.PeriodAverage(metrics, "CpuPercentage"),
                CpuP95          : MetricSeriesAggregates.PeriodP95(metrics, "CpuPercentage"),
                CpuMax          : MetricSeriesAggregates.PeriodMax(metrics, "CpuPercentage"),
                MemAvg          : MetricSeriesAggregates.PeriodAverage(metrics, "MemoryPercentage"),
                MemP95          : MetricSeriesAggregates.PeriodP95(metrics, "MemoryPercentage"),
                MemMax          : MetricSeriesAggregates.PeriodMax(metrics, "MemoryPercentage"),
                DataInMb        : BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "BytesReceived")),
                DataOutMb       : BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "BytesSent")),
                HttpQueueAvg    : MetricSeriesAggregates.PeriodAverage(metrics, "HttpQueueLength"),
                HttpQueueP95    : MetricSeriesAggregates.PeriodP95(metrics, "HttpQueueLength"),
                HttpQueueMax    : MetricSeriesAggregates.PeriodMax(metrics, "HttpQueueLength"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            // Metrics failure is non-fatal — return nulls and an empty data point list
            return (new PlanScalars(null, null, null, null, null, null, null, null, null, null, null), [], null);
        }
    }

    // -------------------------------------------------------------------------
    // Data point extraction
    // -------------------------------------------------------------------------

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

    private static double? BytesToMb(double? bytes) => bytes.HasValue ? Math.Round(bytes.Value / (1024 * 1024), 2) : null;

    private record PlanScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvg, double? MemP95, double? MemMax,
        double? DataInMb, double? DataOutMb,
        double? HttpQueueAvg, double? HttpQueueP95, double? HttpQueueMax);
}
