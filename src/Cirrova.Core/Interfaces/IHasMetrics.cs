using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

/// <summary>
/// Implemented by resource types whose enricher collects Azure Monitor performance metrics.
/// The collection pipeline uses this to extract and persist hourly time-series data points
/// after each run, enabling performance-over-time graphs and utilisation analysis.
/// </summary>
public interface IHasMetrics
{
    /// <summary>
    /// The UTC timestamp at which the Azure Monitor query was issued.
    /// Set even when the resource is stopped and all returned values are null.
    /// Null only when no metrics collection was attempted (no MetricsClient available).
    /// </summary>
    DateTime? MetricsCollectedAt { get; }

    /// <summary>
    /// Returns the hourly data points collected from Azure Monitor during enrichment.
    /// Each element covers a one-hour bucket; values are null for buckets where the
    /// resource was stopped or had no activity.
    /// </summary>
    IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints();
}
