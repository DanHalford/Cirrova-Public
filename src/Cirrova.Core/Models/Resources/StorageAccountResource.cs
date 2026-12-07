using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class StorageAccountResource : AzureResourceBase, IHasMetrics
{
    public string? Kind { get; init; }
    public string? SkuName { get; init; }
    public string? AccessTier { get; init; }

    // Current-state scalars — derived from the most recent non-null hourly bucket at collection time.
    public double? UsedCapacityBytesAvg { get; init; }
    public double? TransactionsTotal { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment. Not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
