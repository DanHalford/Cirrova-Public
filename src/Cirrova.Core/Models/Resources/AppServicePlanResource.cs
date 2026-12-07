using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class AppServicePlanResource : AzureResourceBase, IHasMetrics
{
    public string? Os { get; init; }
    public string? PricingTier { get; init; }
    public int? NumberOfApps { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95, max/total per metric).
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? MemoryPercentAvg { get; init; }
    public double? MemoryPercentP95 { get; init; }
    public double? MemoryPercentMax { get; init; }
    public double? DataInMbTotal { get; init; }
    public double? DataOutMbTotal { get; init; }
    public double? HttpQueueLengthAvg { get; init; }
    public double? HttpQueueLengthP95 { get; init; }
    public double? HttpQueueLengthMax { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment.
    // Not persisted on this entity — extracted by the collection pipeline and
    // written to ResourceMetricDataPoints. Ignored by EF Core.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
