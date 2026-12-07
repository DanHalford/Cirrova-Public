using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="ITenancyRepository"/>.
/// </summary>
public class TenancyRepository(CirrovaDbContext dbContext) : ITenancyRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureSubscription>> GetSubscriptionsAsync(IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var query = dbContext.AzureSubscriptions.Include(s => s.Tenancy).AsQueryable();

        if (allowedTenancyIds is not null)
            query = query.Where(s => allowedTenancyIds.Contains(s.TenancyId));

        return await query
            .OrderBy(s => s.Tenancy.Name)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureTenancy>> GetAllAsync(IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var query = dbContext.AzureTenancies
            .Include(t => t.Credentials)
            .Include(t => t.Subscriptions)
            .AsSplitQuery()
            .AsQueryable();

        if (allowedTenancyIds is not null)
            query = query.Where(t => allowedTenancyIds.Contains(t.Id));

        return await query.OrderBy(t => t.Name).ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureTenancy>> GetAllEnabledAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureTenancies
            .Where(t => t.IsEnabled)
            .Include(t => t.Credentials)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureTenancy>> GetAllEnabledByOrgAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureTenancies
            .Where(t => t.IsEnabled && t.OrganisationId == organisationId)
            .Include(t => t.Credentials)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AzureTenancy?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureTenancies
            .Include(t => t.Credentials)
            .Include(t => t.Subscriptions)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AzureTenancy> AddAsync(AzureTenancy tenancy, CancellationToken cancellationToken = default)
    {
        tenancy.CreatedAt = DateTime.UtcNow;
        dbContext.AzureTenancies.Add(tenancy);
        await dbContext.SaveChangesAsync(cancellationToken);
        return tenancy;
    }

    /// <inheritdoc />
    public async Task UpdateAsync(AzureTenancy tenancy, CancellationToken cancellationToken = default)
    {
        tenancy.UpdatedAt = DateTime.UtcNow;
        dbContext.AzureTenancies.Update(tenancy);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task ReplaceCredentialAsync(
        Guid tenancyId,
        TenancyCredential newCredential,
        CancellationToken cancellationToken = default)
    {
        // ExecuteDeleteAsync bypasses the change tracker, so detach any credential entities
        // that are already loaded into the identity map before issuing the bulk delete.
        // Without this, a subsequent query in the same scope would merge the stale tracked
        // entities with the fresh DB results, producing ghost duplicates in the response.
        foreach (var stale in dbContext.TenancyCredentials.Local
            .Where(c => c.TenancyId == tenancyId)
            .ToList())
        {
            dbContext.Entry(stale).State = EntityState.Detached;
        }

        await dbContext.TenancyCredentials
            .Where(c => c.TenancyId == tenancyId)
            .ExecuteDeleteAsync(cancellationToken);

        dbContext.TenancyCredentials.Add(newCredential);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpsertSubscriptionsAsync(
        Guid tenancyId,
        IReadOnlyList<(string SubscriptionId, string Name)> discovered,
        CancellationToken cancellationToken = default)
    {
        if (discovered.Count == 0)
            return;

        var existingIds = await dbContext.AzureSubscriptions
            .Where(s => s.TenancyId == tenancyId)
            .Select(s => s.SubscriptionId)
            .ToHashSetAsync(cancellationToken);

        var now = DateTime.UtcNow;

        // Bump LastSeenAt for all subscriptions that are already known
        var knownIds = discovered
            .Select(d => d.SubscriptionId)
            .Where(existingIds.Contains)
            .ToList();

        if (knownIds.Count > 0)
        {
            await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId && knownIds.Contains(s.SubscriptionId))
                .ExecuteUpdateAsync(
                    s => s.SetProperty(x => x.LastSeenAt, now),
                    cancellationToken);
        }

        // Insert genuinely new subscriptions
        foreach (var (subId, subName) in discovered)
        {
            if (!existingIds.Contains(subId))
            {
                dbContext.AzureSubscriptions.Add(new AzureSubscription
                {
                    Id           = Guid.NewGuid(),
                    TenancyId    = tenancyId,
                    SubscriptionId = subId,
                    Name         = subName,
                    IsEnabled    = true,
                    FirstSeenAt  = now,
                    LastSeenAt   = now
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TenancyDeletionSummary> GetDeletionSummaryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var subIds = await dbContext.AzureSubscriptions
            .Where(s => s.TenancyId == id)
            .Select(s => s.SubscriptionId)
            .ToListAsync(cancellationToken);

        int resourceCount = 0, costRowCount = 0, anomalyCount = 0, recommendationCount = 0;

        if (subIds.Count > 0)
        {
            var resourceArmIdsQuery = dbContext.AllResources
                .IgnoreQueryFilters()
                .Where(r => subIds.Contains(r.SubscriptionId))
                .Select(r => r.ArmResourceId)
                .Distinct();

            resourceCount = await resourceArmIdsQuery.CountAsync(cancellationToken);

            costRowCount = await dbContext.ResourceDailyCosts
                .Where(c => resourceArmIdsQuery.Contains(c.ResourceArmId))
                .CountAsync(cancellationToken);

            anomalyCount = await dbContext.CostAnomalies
                .Where(a => subIds.Contains(a.SubscriptionId))
                .CountAsync(cancellationToken);

            recommendationCount = await dbContext.Recommendations
                .Where(r => subIds.Contains(r.SubscriptionId))
                .CountAsync(cancellationToken);
        }

        var budgetCount = await dbContext.Budgets
            .Where(b => b.TenancyId == id)
            .CountAsync(cancellationToken);

        return new TenancyDeletionSummary(subIds.Count, resourceCount, costRowCount, anomalyCount, recommendationCount, budgetCount);
    }

    /// <inheritdoc />
    public async Task UpdateCredentialStatusAsync(
        Guid tenancyId,
        CredentialStatus status,
        DateTime lastChecked,
        string? lastError,
        DateTime? failureNotifiedAt = null,
        CancellationToken cancellationToken = default)
    {
        await dbContext.AzureTenancies
            .Where(t => t.Id == tenancyId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.CredentialStatus, status)
                .SetProperty(t => t.CredentialLastChecked, lastChecked)
                .SetProperty(t => t.CredentialLastError, lastError)
                .SetProperty(t => t.CredentialFailureNotifiedAt, failureNotifiedAt),
                cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureTenancy>> GetAllWithInvalidCredentialsAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureTenancies
            .Where(t => t.CredentialStatus == CredentialStatus.Invalid && t.IsEnabled)
            .Include(t => t.Credentials)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureTenancy>> GetInvalidCredentialsByOrgAsync(Guid organisationId, CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureTenancies
            .Where(t => t.OrganisationId == organisationId && t.CredentialStatus == CredentialStatus.Invalid && t.IsEnabled)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var tenancy = await dbContext.AzureTenancies
            .Include(t => t.Subscriptions)
            .FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
            ?? throw new KeyNotFoundException($"AzureTenancy with id '{id}' was not found.");

        var subIds = tenancy.Subscriptions
            .Select(s => s.SubscriptionId)
            .ToList();

        // Retries are enabled on the connection, so a user-initiated transaction must run
        // inside the execution strategy: on a transient failure the whole unit is replayed.
        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var tx = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                if (subIds.Count > 0)
                {
                    // Collect all resource ARM IDs (including soft-deleted) to purge cost rows.
                    var armIds = await dbContext.AllResources
                        .IgnoreQueryFilters()
                        .Where(r => subIds.Contains(r.SubscriptionId))
                        .Select(r => r.ArmResourceId)
                        .Distinct()
                        .ToListAsync(cancellationToken);

                    if (armIds.Count > 0)
                    {
                        await dbContext.ResourceDailyCosts
                            .Where(c => armIds.Contains(c.ResourceArmId))
                            .ExecuteDeleteAsync(cancellationToken);
                    }

                    // Delete resource rows from every concrete TPC table.
                    // ExecuteDeleteAsync does not apply global query filters, so soft-deleted
                    // resources are included automatically.
                    await PurgeResourcesBySubscriptionAsync(dbContext, subIds, cancellationToken);

                    await dbContext.CostAnomalies
                        .Where(a => subIds.Contains(a.SubscriptionId))
                        .ExecuteDeleteAsync(cancellationToken);

                    await dbContext.Recommendations
                        .Where(r => subIds.Contains(r.SubscriptionId))
                        .ExecuteDeleteAsync(cancellationToken);

                }

                // Tenancy-scoped budget
                await dbContext.Budgets
                    .Where(b => b.TenancyId == id)
                    .ExecuteDeleteAsync(cancellationToken);

                // Remove SnapshotRunSubscription entries for this tenancy's subscriptions from
                // ALL runs. Runs may span multiple tenancies, so we only strip the relevant
                // subscription records rather than deleting entire runs indiscriminately.
                if (subIds.Count > 0)
                {
                    await dbContext.SnapshotRunSubscriptions
                        .Where(s => subIds.Contains(s.SubscriptionId))
                        .ExecuteDeleteAsync(cancellationToken);
                }

                // For runs that were specifically associated with this tenancy (TenancyId == id):
                //   - If they now have no remaining subscriptions, delete them entirely.
                //   - If they still cover other tenancies' subscriptions, detach them (TenancyId = null)
                //     so the cross-tenancy history is preserved.
                var tenancyRunSummaries = await dbContext.SnapshotRuns
                    .Where(r => r.TenancyId == id)
                    .Select(r => new { r.Id, HasRemainingSubscriptions = r.Subscriptions.Any() })
                    .ToListAsync(cancellationToken);

                var emptyRunIds = tenancyRunSummaries
                    .Where(r => !r.HasRemainingSubscriptions)
                    .Select(r => r.Id)
                    .ToList();

                if (emptyRunIds.Count > 0)
                {
                    await dbContext.SnapshotRuns
                        .Where(r => emptyRunIds.Contains(r.Id))
                        .ExecuteDeleteAsync(cancellationToken);
                }

                // Detach any remaining runs from this tenancy before we delete it,
                // to avoid the Restrict FK constraint blocking tenancy deletion.
                await dbContext.SnapshotRuns
                    .Where(r => r.TenancyId == id)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.TenancyId, (Guid?)null), cancellationToken);

                // Tenancy removal — CASCADE on DB handles credentials, subscriptions, memberships.
                dbContext.AzureTenancies.Remove(tenancy);
                await dbContext.SaveChangesAsync(cancellationToken);

                await tx.CommitAsync(cancellationToken);
            }
            catch
            {
                await tx.RollbackAsync(cancellationToken);
                throw;
            }
        });
    }

    private static async Task PurgeResourcesBySubscriptionAsync(
        CirrovaDbContext ctx,
        IReadOnlyList<string> subIds,
        CancellationToken ct)
    {
        await ctx.VirtualMachines.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.VirtualMachineScaleSets.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.ManagedDisks.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.DiskSnapshots.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.StorageAccounts.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.LogAnalyticsWorkspaces.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.RecoveryServicesVaults.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.BackupVaults.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.AppServicePlans.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.AppServices.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.FunctionApps.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.LogicApps.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.FrontDoors.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.PublicIpAddresses.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.PrivateEndpoints.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.SqlDatabases.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.RedisCaches.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.KustoClusters.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.CosmosDbAccounts.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.AksClusters.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
        await ctx.Resources.Where(r => subIds.Contains(r.SubscriptionId)).ExecuteDeleteAsync(ct);
    }
}
