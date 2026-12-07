using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ISnapshotRunRepository"/>.
/// </summary>
public class SnapshotRunRepository(CirrovaDbContext dbContext) : ISnapshotRunRepository
{
    /// <inheritdoc />
    public async Task<SnapshotRun> CreateAsync(SnapshotRun run, CancellationToken cancellationToken = default)
    {
        if (run.StartedAt == default)
            run.StartedAt = DateTime.UtcNow;

        dbContext.SnapshotRuns.Add(run);
        await dbContext.SaveChangesAsync(cancellationToken);
        return run;
    }

    /// <inheritdoc />
    public async Task<SnapshotRun?> GetByIdAsync(Guid id, Guid organisationId, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .Include(r => r.Subscriptions)
            .FirstOrDefaultAsync(r => r.Id == id && r.OrganisationId == organisationId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<SnapshotRun>> GetRecentAsync(Guid organisationId, int count = 20, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .Include(r => r.Subscriptions)
            .Where(r => r.OrganisationId == organisationId)
            .OrderByDescending(r => r.StartedAt)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<SnapshotRun> Items, int Total)> GetAllPagedAsync(
        int skip,
        int take,
        string? textSearch,
        Guid[]? orgIdFilter,
        string sortCol,
        bool sortAsc,
        CancellationToken cancellationToken = default)
    {
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        var query = dbContext.SnapshotRuns
            .Include(r => r.Tenancy)
            .Include(r => r.Subscriptions)
            .AsQueryable();

        // Apply filter: text search OR org ID match are ORed so either reason shows the run.
        // Enum columns (Status, RunType, TriggerSource) are stored as strings via HasConversion<string>();
        // EF.Property<string> accesses the raw stored value and translates to SQL LIKE.
        if (!string.IsNullOrWhiteSpace(textSearch) || orgIdFilter is { Length: > 0 })
        {
            var search = textSearch?.Trim() ?? string.Empty;
            var hasText = !string.IsNullOrEmpty(search);
            var hasOrgFilter = orgIdFilter is { Length: > 0 };

            query = query.Where(r =>
                (hasText && (
                    EF.Property<string>(r, "Status").Contains(search) ||
                    EF.Property<string>(r, "RunType").Contains(search) ||
                    EF.Property<string>(r, "TriggerSource").Contains(search) ||
                    (r.TenancyId != null && r.Tenancy!.Name.Contains(search))
                )) ||
                (hasOrgFilter && r.OrganisationId != null && orgIdFilter!.Contains(r.OrganisationId.Value))
            );
        }

        var total = await query.CountAsync(cancellationToken);

        // Sort by columns that live on the run row.
        // "duration" and "organisationName" are applied in-memory by the caller after this query
        // returns the page (sorting 50 items in memory is negligible; total count is unaffected).
        query = (sortCol, sortAsc) switch
        {
            ("status",        true)  => query.OrderBy(r => r.Status).ThenByDescending(r => r.StartedAt),
            ("status",        false) => query.OrderByDescending(r => r.Status).ThenByDescending(r => r.StartedAt),
            ("runType",       true)  => query.OrderBy(r => r.RunType).ThenByDescending(r => r.StartedAt),
            ("runType",       false) => query.OrderByDescending(r => r.RunType).ThenByDescending(r => r.StartedAt),
            ("triggerSource", true)  => query.OrderBy(r => r.TriggerSource).ThenByDescending(r => r.StartedAt),
            ("triggerSource", false) => query.OrderByDescending(r => r.TriggerSource).ThenByDescending(r => r.StartedAt),
            ("tenancyName",   true)  => query.OrderBy(r => r.Tenancy == null ? "" : r.Tenancy.Name).ThenByDescending(r => r.StartedAt),
            ("tenancyName",   false) => query.OrderByDescending(r => r.Tenancy == null ? "" : r.Tenancy.Name).ThenByDescending(r => r.StartedAt),
            (_,               true)  => query.OrderBy(r => r.StartedAt),
            (_,               false) => query.OrderByDescending(r => r.StartedAt),
        };

        var items = await query
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    /// <inheritdoc />
    public async Task<SnapshotRun?> GetByIdInternalAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .Include(r => r.Subscriptions)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpdateAsync(SnapshotRun run, CancellationToken cancellationToken = default)
    {
        // The entity is always loaded (and therefore already tracked) in the same scope before
        // this method is called.  Calling Update(entity) is NOT needed — EF's change tracker
        // already knows about any modified scalar properties and any Added navigation entities.
        // More importantly, Update() recursively marks every reachable entity in the graph as
        // Modified, which causes spurious UPDATEs for unrelated entities (tenancy, credentials,
        // subscriptions) and triggers DbUpdateConcurrencyException when those rows aren't found.
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddSubscriptionAsync(SnapshotRunSubscription subscription, CancellationToken cancellationToken = default)
    {
        dbContext.SnapshotRunSubscriptions.Add(subscription);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task CreateRangeAsync(IReadOnlyList<SnapshotRun> runs, CancellationToken cancellationToken = default)
    {
        dbContext.SnapshotRuns.AddRange(runs);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task AddSubscriptionRangeAsync(IReadOnlyList<SnapshotRunSubscription> subscriptions, CancellationToken cancellationToken = default)
    {
        dbContext.SnapshotRunSubscriptions.AddRange(subscriptions);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> MarkOrphanedRunsAsync(CancellationToken cancellationToken = default)
    {
        var orphans = await dbContext.SnapshotRuns
            .Where(r => r.Status == RunStatus.Running || r.Status == RunStatus.Processing)
            .ToListAsync(cancellationToken);

        if (orphans.Count == 0)
            return 0;

        var now = DateTime.UtcNow;
        foreach (var run in orphans)
        {
            run.Status       = RunStatus.Failed;
            run.CompletedAt  = now;
            run.ErrorMessage = "Run terminated unexpectedly — process restarted before it could complete.";
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return orphans.Count;
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var run = await dbContext.SnapshotRuns.FindAsync([id], cancellationToken)
            ?? throw new KeyNotFoundException($"SnapshotRun with id '{id}' was not found.");

        // SnapshotRunSubscriptions cascade automatically via DeleteBehavior.Cascade.
        dbContext.SnapshotRuns.Remove(run);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> PurgeCompletedOlderThanAsync(
        Guid organisationId, DateTime cutoff, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .Where(r => r.OrganisationId == organisationId
                     && r.StartedAt < cutoff
                     && (r.Status == RunStatus.Completed || r.Status == RunStatus.Failed))
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<int> DeleteAllForOrganisationAsync(
        Guid organisationId, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .Where(r => r.OrganisationId == organisationId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(Guid RunId, Guid? OrganisationId)>> MarkTimedOutRunsAsync(
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - timeout;

        var stale = await dbContext.SnapshotRuns
            .Where(r => (r.Status == RunStatus.Running || r.Status == RunStatus.Processing)
                     && r.StartedAt < cutoff)
            .ToListAsync(cancellationToken);

        if (stale.Count == 0)
            return [];

        var now    = DateTime.UtcNow;
        var result = new List<(Guid, Guid?)>(stale.Count);

        foreach (var run in stale)
        {
            run.Status       = RunStatus.Failed;
            run.CompletedAt  = now;
            run.ErrorMessage = $"Run exceeded the {(int)timeout.TotalMinutes}-minute platform watchdog timeout and was forcibly terminated.";
            result.Add((run.Id, run.OrganisationId));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return result;
    }

    /// <inheritdoc />
    public async Task<int> CountCompletedForOrganisationAsync(
        Guid organisationId, CancellationToken cancellationToken = default)
    {
        return await dbContext.SnapshotRuns
            .CountAsync(r => r.OrganisationId == organisationId && r.Status == RunStatus.Completed, cancellationToken);
    }
}
