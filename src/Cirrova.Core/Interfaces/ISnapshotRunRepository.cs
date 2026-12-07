using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ISnapshotRunRepository
{
    Task<SnapshotRun> CreateAsync(SnapshotRun run, CancellationToken cancellationToken = default);
    Task<SnapshotRun?> GetByIdAsync(Guid id, Guid organisationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a run by ID without organisation scoping. For use by trusted background services only.
    /// </summary>
    Task<SnapshotRun?> GetByIdInternalAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SnapshotRun>> GetRecentAsync(Guid organisationId, int count = 20, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a paginated, optionally filtered and sorted page of runs across all organisations.
    /// For platform admin use only. Includes the Tenancy navigation property.
    /// </summary>
    /// <param name="skip">Number of rows to skip.</param>
    /// <param name="take">Number of rows to return.</param>
    /// <param name="textSearch">
    /// Optional free-text filter applied against Status, RunType, TriggerSource and TenancyName.
    /// </param>
    /// <param name="orgIdFilter">
    /// When non-null, restricts results to runs belonging to any of the listed organisation IDs.
    /// Combine with <paramref name="textSearch"/> using OR so that an org-name match also shows
    /// runs whose other fields don't match the search term.
    /// </param>
    /// <param name="sortCol">Column to sort by (startedAt, status, runType, triggerSource, tenancyName).</param>
    /// <param name="sortAsc">True for ascending, false for descending.</param>
    Task<(IReadOnlyList<SnapshotRun> Items, int Total)> GetAllPagedAsync(
        int skip,
        int take,
        string? textSearch,
        Guid[]? orgIdFilter,
        string sortCol,
        bool sortAsc,
        CancellationToken cancellationToken = default);
    Task UpdateAsync(SnapshotRun run, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a single per-subscription tracking row for a run.
    /// Saving via the DbSet directly avoids an EF Core 9 issue where adding entities
    /// through a collection navigation property causes the INSERT to use an OUTPUT-based
    /// path that omits the client-supplied GUID, resulting in 0 rows affected.
    /// </summary>
    Task AddSubscriptionAsync(SnapshotRunSubscription subscription, CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently removes a run and all of its collected resource data from the database.
    /// </summary>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds all runs still in <see cref="RunStatus.Running"/> state and marks them as
    /// <see cref="RunStatus.Failed"/>. Called at process startup to recover runs that were
    /// interrupted by a crash or restart and never had a chance to write their final status.
    /// </summary>
    /// <returns>The number of runs that were updated.</returns>
    Task<int> MarkOrphanedRunsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes all completed or failed snapshot runs for the given organisation
    /// whose <see cref="SnapshotRun.StartedAt"/> is earlier than <paramref name="cutoff"/>.
    /// Returns the number of runs deleted.
    /// </summary>
    Task<int> PurgeCompletedOlderThanAsync(Guid organisationId, DateTime cutoff, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the number of runs with <see cref="RunStatus.Completed"/> for the given organisation.
    /// Used to determine whether a just-completed run is the first successful ingestion.
    /// </summary>
    Task<int> CountCompletedForOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes all snapshot runs for the given organisation regardless of status.
    /// Called as part of organisation deletion after all tenancy data has been removed.
    /// Returns the number of runs deleted.
    /// </summary>
    Task<int> DeleteAllForOrganisationAsync(Guid organisationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bulk-inserts a batch of runs in a single <c>SaveChanges</c> call.
    /// Used by the demo backfill service to avoid per-row round trips.
    /// </summary>
    Task CreateRangeAsync(IReadOnlyList<SnapshotRun> runs, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bulk-inserts a batch of per-subscription tracking rows in a single <c>SaveChanges</c> call.
    /// </summary>
    Task AddSubscriptionRangeAsync(IReadOnlyList<SnapshotRunSubscription> subscriptions, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds all runs still in <see cref="RunStatus.Running"/> or <see cref="RunStatus.Processing"/>
    /// state whose <see cref="SnapshotRun.StartedAt"/> is older than <paramref name="timeout"/>,
    /// marks them as <see cref="RunStatus.Failed"/>, and returns their IDs and organisation IDs
    /// so the caller can emit audit events.
    /// </summary>
    Task<IReadOnlyList<(Guid RunId, Guid? OrganisationId)>> MarkTimedOutRunsAsync(
        TimeSpan timeout, CancellationToken cancellationToken = default);
}
