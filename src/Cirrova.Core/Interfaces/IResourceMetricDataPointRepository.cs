using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IResourceMetricDataPointRepository
{
    /// <summary>
    /// Upserts a batch of metric data points keyed on <c>(ResourceArmId, MetricName, PeriodStart)</c>.
    /// Re-collecting the same time window is idempotent.
    /// </summary>
    Task BulkUpsertAsync(IEnumerable<ResourceMetricDataPoint> dataPoints, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns chronologically-ordered data points for a single metric on a single resource,
    /// limited to the requested number of days of history.
    /// </summary>
    Task<IReadOnlyList<MetricSeriesPoint>> GetSeriesAsync(
        string armResourceId,
        string metricName,
        int maxDays = 30,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all metric names for which data exists for the given resource,
    /// useful for dynamically populating chart selectors in the UI.
    /// </summary>
    Task<IReadOnlyList<string>> GetAvailableMetricsAsync(
        string armResourceId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns raw data points for a specific metric across multiple resources from a given start time.
    /// Used for bulk analysis such as recommendation evaluation.
    /// </summary>
    Task<IReadOnlyList<ResourceMetricDataPoint>> GetSeriesForResourcesAsync(
        IEnumerable<string> armResourceIds,
        string metricName,
        DateTime from,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total number of metric data points stored in ADX.
    /// </summary>
    Task<long> CountAsync(CancellationToken cancellationToken = default);
}
