namespace Cirrova.Core.Models;

/// <summary>
/// A single data point returned from a metric series history query, used to
/// populate performance-over-time graphs in the UI.
/// </summary>
public class MetricSeriesPoint
{
    public DateTime PeriodStart { get; init; }
    public DateTime PeriodEnd { get; init; }

    /// <summary>Average value for the period. Null when the resource was stopped.</summary>
    public double? Average { get; init; }

    /// <summary>Peak value for the period. Null for count-based metrics.</summary>
    public double? Maximum { get; init; }

    /// <summary>Aggregate total for the period. Null for rate/percentage metrics.</summary>
    public double? Total { get; init; }

    /// <summary>Minimum value for the period. Used for metrics where the low-water mark is meaningful (e.g. available memory).</summary>
    public double? Minimum { get; init; }
}
