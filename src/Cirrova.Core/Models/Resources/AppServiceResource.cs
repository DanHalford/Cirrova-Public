using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Core.Models.Resources;

public class AppServiceResource : AzureResourceBase, IHasMetrics
{
    public string? AppServicePlanName { get; init; }
    public string? PricingTier { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95, max per metric).
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? MemoryWorkingSetMbAvg { get; init; }
    public double? MemoryWorkingSetMbP95 { get; init; }
    public double? MemoryWorkingSetMbMax { get; init; }
    public long? RequestsPerHour { get; init; }
    public double? AverageResponseTimeMs { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment.
    // Not persisted on this entity — extracted by the collection pipeline and
    // written to ResourceMetricDataPoints. Ignored by EF Core.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
