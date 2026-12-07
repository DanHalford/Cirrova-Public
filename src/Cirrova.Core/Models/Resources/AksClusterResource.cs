using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Core.Models.Resources;

public class AksClusterResource : AzureResourceBase, IHasMetrics
{
    public string? KubernetesVersion { get; init; }
    public string? ProvisioningState { get; init; }

    /// <summary>Total number of agent node pools defined on the cluster.</summary>
    public int? NodePoolCount { get; init; }

    /// <summary>VM size of the first system-mode node pool, e.g. "Standard_D4s_v3".</summary>
    public string? SystemNodePoolVmSize { get; init; }

    /// <summary>CNI network plugin: "azure", "kubenet", or "none".</summary>
    public string? NetworkPlugin { get; init; }

    // -----------------------------------------------------------------------
    // Metric aggregates across the collection window
    // -----------------------------------------------------------------------

    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }

    public double? MemoryRssPercentAvg { get; init; }
    public double? MemoryRssPercentP95 { get; init; }
    public double? MemoryRssPercentMax { get; init; }

    /// <summary>Average total node count (across all pools) over the lookback window.</summary>
    public double? NodeCountAvg { get; init; }

    /// <summary>Peak total node count observed during the lookback window.</summary>
    public double? NodeCountMax { get; init; }

    public DateTime? MetricsCollectedAt { get; init; }

    // Not persisted — extracted by the collection pipeline after enrichment.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
