using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class RedisCacheResource : AzureResourceBase, IHasMetrics
{
    public string? Sku { get; init; }
    public string? Size { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95 per metric).
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? UsedMemoryPercentAvg { get; init; }
    public double? UsedMemoryPercentP95 { get; init; }
    public double? UsedMemoryPercentMax { get; init; }
    public double? OperationsPerSecAvg { get; init; }
    public double? OperationsPerSecP95 { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment. Not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
