namespace Cirrova.Core.Models;

/// <summary>
/// A single time-bucketed performance metric reading for an Azure resource,
/// as returned by Azure Monitor.  One row per resource, per metric, per hour.
/// Upserted on each collection run keyed on <c>(ResourceArmId, MetricName, PeriodStart)</c>,
/// so re-collecting the same time window is idempotent.
/// </summary>
public class ResourceMetricDataPoint
{
    /// <summary>Normalised ARM resource ID (lower-case, no trailing slash).</summary>
    public string ResourceArmId { get; init; } = string.Empty;

    /// <summary>
    /// Standardised metric name (e.g. "cpu_percent", "memory_working_set_mb", "requests").
    /// Defined per resource type by the enricher that produces it.
    /// </summary>
    public string MetricName { get; init; } = string.Empty;

    /// <summary>Inclusive start of the hourly bucket (UTC).</summary>
    public DateTime PeriodStart { get; init; }

    /// <summary>Exclusive end of the hourly bucket (UTC).</summary>
    public DateTime PeriodEnd { get; init; }

    /// <summary>
    /// Average value within the bucket.
    /// Null when the resource was stopped or had no activity during this period.
    /// </summary>
    public double? Average { get; init; }

    /// <summary>Peak value within the bucket. Null for count-based metrics.</summary>
    public double? Maximum { get; init; }

    /// <summary>Aggregate total within the bucket. Null for rate/percentage metrics.</summary>
    public double? Total { get; init; }

    /// <summary>Minimum value within the bucket. Used for metrics where the low-water mark is meaningful (e.g. available memory).</summary>
    public double? Minimum { get; init; }
}
