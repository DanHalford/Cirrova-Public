using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ICostAnomalyRepository
{
    /// <summary>Returns paginated anomalies matching the given filter.</summary>
    Task<(IReadOnlyList<CostAnomaly> Items, int Total)> GetFilteredAsync(
        CostAnomalyFilter filter, int skip, int take, CancellationToken ct = default);

    /// <summary>Returns a per-severity summary of active anomalies.</summary>
    Task<IReadOnlyList<CostAnomalySummary>> GetSeveritySummariesAsync(
        CostAnomalyFilter filter, CancellationToken ct = default);

    /// <summary>
    /// Returns the number of anomalies still awaiting attention — status Active only,
    /// so acknowledged and resolved anomalies are excluded. Used for the nav badge.
    /// </summary>
    Task<int> GetUnacknowledgedCountAsync(
        CostAnomalyFilter filter, CancellationToken ct = default);

    /// <summary>
    /// Marks an anomaly as acknowledged by the user.
    /// When <paramref name="allowedTenancyIds"/> is provided, the anomaly must belong to one of those tenancies.
    /// </summary>
    Task<bool> AcknowledgeAsync(Guid id, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default);

    /// <summary>
    /// Returns all Active/Acknowledged anomalies for the given subscriptions, plus any Resolved
    /// anomalies that were resolved on or after <paramref name="since"/>. Used by the detector
    /// to deduplicate and reactivate recurring anomalies within the detection lookback window.
    /// </summary>
    Task<IReadOnlyList<CostAnomaly>> GetRecentForSubscriptionsAsync(
        IEnumerable<string> subscriptionIds, DateTime since, CancellationToken ct = default);

    /// <summary>Inserts new anomalies and updates existing ones.</summary>
    Task UpsertAsync(IEnumerable<CostAnomaly> anomalies, CancellationToken ct = default);

    /// <summary>
    /// Marks the specified anomalies as resolved (cost returned to normal). Unscoped — for
    /// internal use by the detector. User-facing callers should use the single-anomaly
    /// overload, which enforces tenancy access.
    /// </summary>
    Task ResolveAsync(IEnumerable<Guid> anomalyIds, CancellationToken ct = default);

    /// <summary>
    /// Marks a single anomaly as resolved, but only if it belongs to one of
    /// <paramref name="allowedTenancyIds"/>. Returns false if the anomaly does not exist or
    /// is outside that set.
    /// </summary>
    Task<bool> ResolveAsync(Guid anomalyId, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default);

    /// <summary>
    /// Permanently deletes anomalies for the given organisation whose
    /// <see cref="CostAnomaly.AnomalyStartDate"/> is earlier than <paramref name="cutoff"/>.
    /// Returns the number of rows deleted.
    /// </summary>
    Task<int> PurgeOlderThanAsync(Guid organisationId, DateOnly cutoff, CancellationToken ct = default);
}
