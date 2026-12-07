using Azure.Monitor.Query.Models;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Shared helpers for computing period-wide summary statistics from Azure Monitor metric series.
/// Used by enrichers to produce average, p95, and max scalars across the full collection window
/// rather than the value from just the most recent hourly bucket.
/// </summary>
internal static class MetricSeriesAggregates
{
    /// <summary>Mean of all non-null Average values across the series.</summary>
    public static double? PeriodAverage(IReadOnlyList<MetricResult> metrics, string name)
        => PeriodAverage(metrics, name, v => v.Average);

    /// <summary>Mean of a projected value across all series buckets.</summary>
    public static double? PeriodAverage(IReadOnlyList<MetricResult> metrics, string name, Func<MetricValue, double?> selector)
    {
        var values = NonNullValues(metrics, name, selector);
        return values.Count == 0 ? null : values.Average();
    }

    /// <summary>95th percentile of all non-null Average values across the series.</summary>
    public static double? PeriodP95(IReadOnlyList<MetricResult> metrics, string name)
        => PeriodP95(metrics, name, v => v.Average);

    /// <summary>95th percentile of a projected value across all series buckets.</summary>
    public static double? PeriodP95(IReadOnlyList<MetricResult> metrics, string name, Func<MetricValue, double?> selector)
    {
        var values = NonNullValues(metrics, name, selector);
        if (values.Count == 0) return null;
        values.Sort();
        var idx = (int)Math.Ceiling(0.95 * values.Count) - 1;
        return values[Math.Max(0, idx)];
    }

    /// <summary>Maximum of all non-null Maximum values across the series.</summary>
    public static double? PeriodMax(IReadOnlyList<MetricResult> metrics, string name)
        => PeriodMax(metrics, name, v => v.Maximum);

    /// <summary>Maximum of a projected value across all series buckets.</summary>
    public static double? PeriodMax(IReadOnlyList<MetricResult> metrics, string name, Func<MetricValue, double?> selector)
    {
        var values = NonNullValues(metrics, name, selector);
        return values.Count == 0 ? null : values.Max();
    }

    /// <summary>Minimum of all non-null Minimum values across the series.</summary>
    public static double? PeriodMin(IReadOnlyList<MetricResult> metrics, string name)
        => PeriodMin(metrics, name, v => v.Minimum);

    /// <summary>Minimum of a projected value across all series buckets.</summary>
    public static double? PeriodMin(IReadOnlyList<MetricResult> metrics, string name, Func<MetricValue, double?> selector)
    {
        var values = NonNullValues(metrics, name, selector);
        return values.Count == 0 ? null : values.Min();
    }

    /// <summary>Sum of all non-null Total values across the series.</summary>
    public static double? PeriodTotal(IReadOnlyList<MetricResult> metrics, string name)
        => PeriodTotal(metrics, name, v => v.Total);

    /// <summary>Sum of a projected value across all series buckets.</summary>
    public static double? PeriodTotal(IReadOnlyList<MetricResult> metrics, string name, Func<MetricValue, double?> selector)
    {
        var values = NonNullValues(metrics, name, selector);
        return values.Count == 0 ? null : values.Sum();
    }

    // -------------------------------------------------------------------------

    private static List<double> NonNullValues(
        IReadOnlyList<MetricResult> metrics,
        string name,
        Func<MetricValue, double?> selector)
    {
        var series = metrics
            .FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?.TimeSeries.FirstOrDefault()?.Values;

        if (series is null) return [];

        return series
            .Select(v => selector(v))
            .Where(v => v.HasValue)
            .Select(v => v!.Value)
            .ToList();
    }
}
