using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class LogicAppResource : AzureResourceBase, IHasMetrics
{
    /// <summary>Hosting plan SKU, e.g. "Standard", "Free".</summary>
    public string? Plan { get; init; }

    /// <summary>Workflow state, e.g. "Enabled", "Disabled", "Suspended".</summary>
    public string? State { get; init; }

    // Period-wide run count aggregates.
    public long? RunsStartedTotal { get; init; }
    public long? RunsSucceededTotal { get; init; }
    public long? RunsFailedTotal { get; init; }
    public long? RunsThrottledTotal { get; init; }

    /// <summary>Average latency of completed workflow actions over the collection window (ms).</summary>
    public double? ActionLatencyAvgMs { get; init; }

    /// <summary>Average latency of completed workflow triggers over the collection window (ms).</summary>
    public double? TriggerLatencyAvgMs { get; init; }

    public DateTime? MetricsCollectedAt { get; init; }

    // Transient — extracted by the collection pipeline, not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
