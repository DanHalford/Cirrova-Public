using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class VirtualMachineResource : AzureResourceBase, IHasMetrics
{
    public string? OsType { get; init; }
    public string? VmSize { get; init; }
    public string? Status { get; init; }
    public string? PublicIpAddress { get; init; }

    /// <summary>
    /// Azure Hybrid Benefit / BYOS licence type applied to this VM.
    /// <c>"Windows_Server"</c> means AHUB is active; <c>null</c> means standard (PAYG) licensing.
    /// </summary>
    public string? LicenseType { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95, max/min per metric).
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? AvailableMemoryMbAvg { get; init; }
    public double? AvailableMemoryMbP95 { get; init; }
    public double? AvailableMemoryMbMin { get; init; }

    // Disk IOPS
    public double? DiskReadOpsPerSecAvg { get; init; }
    public double? DiskReadOpsPerSecP95 { get; init; }
    public double? DiskWriteOpsPerSecAvg { get; init; }
    public double? DiskWriteOpsPerSecP95 { get; init; }

    // Disk throughput (bytes/sec)
    public double? DiskReadBytesPerSecAvg { get; init; }
    public double? DiskReadBytesPerSecP95 { get; init; }
    public double? DiskWriteBytesPerSecAvg { get; init; }
    public double? DiskWriteBytesPerSecP95 { get; init; }

    // Network throughput (total bytes over the collection window, stored as MB)
    public double? NetworkInMbTotal { get; init; }
    public double? NetworkOutMbTotal { get; init; }

    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points — extracted by the collection pipeline, not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
