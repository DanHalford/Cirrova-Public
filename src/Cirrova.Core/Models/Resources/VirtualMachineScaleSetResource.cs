using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class VirtualMachineScaleSetResource : AzureResourceBase, IHasMetrics
{
    public string? OsType { get; init; }
    public string? SkuName { get; init; }

    /// <summary>
    /// Azure Hybrid Benefit / BYOS licence type applied to this scale set.
    /// <c>"Windows_Server"</c> means AHUB is active; <c>null</c> means standard (PAYG) licensing.
    /// </summary>
    public string? LicenseType { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95 per metric).
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? NetworkInMbTotal { get; init; }
    public double? NetworkOutMbTotal { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment. Not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
