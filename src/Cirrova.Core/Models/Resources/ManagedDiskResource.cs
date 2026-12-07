using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class ManagedDiskResource : AzureResourceBase, IHasMetrics
{
    public string? StorageType { get; init; }
    public int? SizeGb { get; init; }

    /// <summary>
    /// The current attachment state of the disk as reported by Azure
    /// (e.g. "Attached", "Unattached", "Reserved", "ActiveSAS").
    /// </summary>
    public string? DiskState { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95 per metric).
    public double? ReadOpsPerSecAvg { get; init; }
    public double? ReadOpsPerSecP95 { get; init; }
    public double? WriteOpsPerSecAvg { get; init; }
    public double? WriteOpsPerSecP95 { get; init; }
    public double? ReadBytesPerSecAvg { get; init; }
    public double? ReadBytesPerSecP95 { get; init; }
    public double? WriteBytesPerSecAvg { get; init; }
    public double? WriteBytesPerSecP95 { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment. Not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
