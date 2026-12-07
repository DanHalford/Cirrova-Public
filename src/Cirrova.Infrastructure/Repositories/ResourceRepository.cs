using System.Text.Json;
using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Cirrova.Core.Models.Tagging;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IResourceRepository"/>.
/// </summary>
public class ResourceRepository(CirrovaDbContext dbContext, IMemoryCache cache, ILogger<ResourceRepository> logger) : IResourceRepository
{
    private const int BulkBatchSize = 200;

    /// <inheritdoc />
    /// <remarks>
    /// Upserts are keyed on <c>ArmResourceId</c>.  For existing rows EF issues an UPDATE
    /// that skips the <c>Id</c> column (configured with <c>AfterSaveBehavior.Ignore</c>),
    /// preserving the stable surrogate GUID.  New rows receive a freshly-generated <c>Id</c>.
    /// Processed in batches of <see cref="BulkBatchSize"/> to bound memory pressure.
    ///
    /// When a resource's concrete type changes between runs (e.g. a formerly-Generic resource
    /// now has a dedicated enricher), its row must be deleted from the old table before being
    /// inserted into the new one.  We detect this by comparing existence in the overall
    /// AllResources UNION view against existence in each resource's specific concrete table.
    /// </remarks>
    public async Task BulkUpsertAsync(
        IEnumerable<AzureResourceBase> resources,
        CancellationToken cancellationToken = default)
    {
        var resourceList = resources.ToList();
        if (resourceList.Count == 0) return;

        var incomingIds = resourceList.Select(r => r.ArmResourceId).Distinct().ToList();

        // IDs that exist anywhere across all concrete tables — including previously-deleted
        // rows (IgnoreQueryFilters) so we don't try to INSERT a duplicate PK for a resource
        // that was marked deleted and has since reappeared in Azure.
        var allExistingIds = await dbContext.AllResources
            .IgnoreQueryFilters()
            .Where(r => incomingIds.Contains(r.ArmResourceId))
            .Select(r => r.ArmResourceId)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

        // IDs that exist in the CORRECT target concrete table, mapped to their stable DB Guid.
        // Used to (a) distinguish INSERT vs UPDATE and (b) apply the correct PK to the
        // incoming resource so EF's UPDATE WHERE Id = @pk targets the right row.
        var existsInCorrectTable = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var group in resourceList.GroupBy(r => r.GetType()))
        {
            var candidateIds = group
                .Select(r => r.ArmResourceId)
                .Where(allExistingIds.Contains)
                .ToList();
            if (candidateIds.Count == 0) continue;

            var found = await QueryConcreteIdsAsync(group.Key, candidateIds, cancellationToken);
            foreach (var (armId, dbId) in found)
                existsInCorrectTable[armId] = dbId;
        }

        // Resources whose ArmResourceId is in the DB but in the WRONG table must be deleted
        // so they can be re-inserted into the correct table.
        var migratedIds = allExistingIds
            .Where(id => !existsInCorrectTable.ContainsKey(id))
            .ToList();

        if (migratedIds.Count > 0)
        {
            var stale = await dbContext.AllResources
                .IgnoreQueryFilters()
                .Where(r => migratedIds.Contains(r.ArmResourceId))
                .ToListAsync(cancellationToken);
            dbContext.RemoveRange(stale);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var now = DateTime.UtcNow;
        var batch = new List<AzureResourceBase>(BulkBatchSize);

        foreach (var resource in resourceList)
        {
            if (existsInCorrectTable.TryGetValue(resource.ArmResourceId, out var existingId))
            {
                // Patch the stable DB Id onto the incoming entity so EF's UPDATE
                // WHERE Id = @pk targets the existing row rather than a fresh GUID.
                // FirstSeenAt is configured with AfterSaveBehavior.Ignore so it is
                // never included in the UPDATE statement — the original value is preserved.
                resource.Id = existingId;
                UpdateInConcreteSet(resource);
            }
            else
            {
                // New resource — record when Cirrova first observed it.
                resource.FirstSeenAt = now;
                AddToConcreteSet(resource);
            }

            batch.Add(resource);

            if (batch.Count >= BulkBatchSize)
            {
                try
                {
                    await SaveBatchAsync(cancellationToken);
                    await SyncTagsAsync(batch, cancellationToken);
                }
                finally
                {
                    foreach (var r in batch)
                        dbContext.Entry(r).State = EntityState.Detached;
                    batch.Clear();
                }
            }
        }

        if (batch.Count > 0)
        {
            try
            {
                await SaveBatchAsync(cancellationToken);
                await SyncTagsAsync(batch, cancellationToken);
            }
            finally
            {
                foreach (var r in batch)
                    dbContext.Entry(r).State = EntityState.Detached;
            }
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// Upserts are keyed on <c>(ResourceArmId, Date)</c>.  Existing rows are updated only
    /// when the cost value differs; new rows are inserted.
    /// </remarks>
    public async Task BulkUpsertDailyCostsAsync(
        IEnumerable<ResourceDailyCost> costs,
        CancellationToken cancellationToken = default)
    {
        var costList = costs.ToList();
        if (costList.Count == 0) return;

        var incomingArmIds = costList.Select(c => c.ResourceArmId).Distinct().ToList();

        // Build a set of (ResourceArmId, Date) pairs that already exist.
        var existingKeys = await dbContext.ResourceDailyCosts
            .Where(c => incomingArmIds.Contains(c.ResourceArmId))
            .Select(c => new { c.ResourceArmId, c.Date })
            .ToListAsync(cancellationToken);

        var existingSet = existingKeys
            .Select(k => (k.ResourceArmId, k.Date))
            .ToHashSet();

        var batch = new List<ResourceDailyCost>(BulkBatchSize);

        foreach (var cost in costList)
        {
            if (existingSet.Contains((cost.ResourceArmId, cost.Date)))
                dbContext.ResourceDailyCosts.Update(cost);
            else
                dbContext.ResourceDailyCosts.Add(cost);

            batch.Add(cost);

            if (batch.Count >= BulkBatchSize)
            {
                try
                {
                    await dbContext.SaveChangesAsync(cancellationToken);
                }
                finally
                {
                    foreach (var c in batch)
                        dbContext.Entry(c).State = EntityState.Detached;
                    batch.Clear();
                }
            }
        }

        if (batch.Count > 0)
        {
            try
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }
            finally
            {
                foreach (var c in batch)
                    dbContext.Entry(c).State = EntityState.Detached;
            }
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AzureResourceBase>> GetAllAsync(
        int skip = 0,
        int take = 500,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.AllResources
            .OrderBy(r => r.ResourceTypeFriendly)
            .ThenBy(r => r.Name)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResourceWithCost>> GetAllWithCostsAsync(
        int skip = 0,
        int take = 500,
        CancellationToken cancellationToken = default)
    {
        var resources = await dbContext.AllResources
            .OrderBy(r => r.ResourceTypeFriendly)
            .ThenBy(r => r.Name)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        var armIds = resources.Select(r => r.ArmResourceId).ToList();
        var costs = await FetchCostLookupAsync(armIds, cancellationToken);
        var tags = await FetchVisibleTagsAsync(armIds, cancellationToken);

        return resources
            .Select(r => ToResourceWithCost(r, costs, tags))
            .ToList();
    }

    /// <inheritdoc />
    public async Task<(IReadOnlyList<ResourceWithCost> Items, int Total)> GetFilteredWithCostsAsync(
        ResourceFilter filter,
        int skip = 0,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        // Left-join AllResources to ResourceCostSummaries so cost filtering and sorting work inline.
        // When IncludeDeleted is set we bypass the global query filter (DeletedAt == null) and
        // restrict deleted resources to those removed within the last 30 days.
        var resourceSet = filter.IncludeDeleted
            ? dbContext.AllResources.IgnoreQueryFilters()
            : dbContext.AllResources;

        var query = from r in resourceSet
                    join c in dbContext.ResourceCostSummaries
                        on r.ArmResourceId equals c.ResourceArmId into costGroup
                    from cost in costGroup.DefaultIfEmpty()
                    select new { Resource = r, Cost = cost };

        if (filter.IncludeDeleted)
        {
            var deletedCutoff = DateTime.UtcNow.AddDays(-29);
            query = query.Where(x => x.Resource.DeletedAt == null || x.Resource.DeletedAt >= deletedCutoff);
        }

        if (!string.IsNullOrWhiteSpace(filter.SubscriptionId))
            query = query.Where(x => x.Resource.SubscriptionId == filter.SubscriptionId);

        if (!string.IsNullOrWhiteSpace(filter.ResourceGroup))
            query = query.Where(x => x.Resource.ResourceGroup.ToLower() == filter.ResourceGroup.ToLower());

        if (!string.IsNullOrWhiteSpace(filter.ResourceType))
            query = query.Where(x =>
                x.Resource.ArmResourceType == filter.ResourceType ||
                x.Resource.ResourceTypeFriendly == filter.ResourceType);

        if (!string.IsNullOrWhiteSpace(filter.Location))
            query = query.Where(x => x.Resource.Location.ToLower() == filter.Location.ToLower());

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var pattern = LikePattern.Contains(filter.Search.Trim());
            query = query.Where(x => EF.Functions.ILike(x.Resource.Name, pattern));
        }

        if (filter.MinMonthlyCost.HasValue)
            query = query.Where(x => x.Cost != null && x.Cost.EstimatedMonthlyCost >= filter.MinMonthlyCost.Value);

        if (filter.MaxMonthlyCost.HasValue)
            query = query.Where(x => x.Cost != null && x.Cost.EstimatedMonthlyCost <= filter.MaxMonthlyCost.Value);

        if (filter.TenancyId.HasValue)
        {
            var tenancySubIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == filter.TenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            query = query.Where(x => tenancySubIds.Contains(x.Resource.SubscriptionId));
        }

        if (filter.AllowedTenancyIds is not null)
        {
            if (filter.AllowedTenancyIds.Count == 0)
                return ([], 0);

            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(filter.AllowedTenancyIds, cancellationToken);
            query = query.Where(x => allowedSubIds.Contains(x.Resource.SubscriptionId));
        }

        if (filter.UntaggedOnly)
            query = query.Where(x => !dbContext.ResourceTags.Any(t =>
                t.ArmResourceId == x.Resource.ArmResourceId && !t.Key.StartsWith(ResourceTagParser.HiddenTagPrefix)));

        if (filter.NewOnly)
        {
            var newCutoff = DateTime.UtcNow.AddDays(-7);
            query = query.Where(x => x.Resource.FirstSeenAt >= newCutoff);
        }

        if (filter.ExpiredOnly)
        {
            var now = DateTime.UtcNow;
            query = query.Where(x => x.Resource.ExpiresAt != null && x.Resource.ExpiresAt < now);
        }

        if (filter.ExpiringWithinDays.HasValue)
        {
            var now = DateTime.UtcNow;
            var cutoff = now.AddDays(filter.ExpiringWithinDays.Value);
            query = query.Where(x => x.Resource.ExpiresAt != null && x.Resource.ExpiresAt >= now && x.Resource.ExpiresAt <= cutoff);
        }

        if (filter.ExpireBefore.HasValue)
        {
            query = query.Where(x => x.Resource.ExpiresAt != null && x.Resource.ExpiresAt <= filter.ExpireBefore.Value);
        }

        // Tag key/value filtering against the normalised ResourceTags table. Key and value
        // comparisons are case-insensitive (column collation).
        if (!string.IsNullOrWhiteSpace(filter.TagKey))
        {
            var tagKey = filter.TagKey.Trim();
            if (!string.IsNullOrWhiteSpace(filter.TagValue))
            {
                var tagValue = filter.TagValue.Trim();
                query = query.Where(x => dbContext.ResourceTags.Any(t =>
                    t.ArmResourceId == x.Resource.ArmResourceId && t.Key == tagKey && t.Value == tagValue));
            }
            else
            {
                query = query.Where(x => dbContext.ResourceTags.Any(t =>
                    t.ArmResourceId == x.Resource.ArmResourceId && t.Key == tagKey));
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.MissingTagKey))
        {
            var missingKey = filter.MissingTagKey.Trim();
            query = query.Where(x =>
                !dbContext.ResourceTypeTagSupport.Any(s =>
                    !s.SupportsTags && s.ArmResourceType == x.Resource.ArmResourceType.ToLower()) &&
                !dbContext.ResourceTags.Any(t =>
                    t.ArmResourceId == x.Resource.ArmResourceId && t.Key == missingKey && t.Value.Trim() != ""));
        }

        var total = await query.CountAsync(cancellationToken);

        query = (filter.SortBy.ToLowerInvariant(), filter.SortDir.ToLowerInvariant()) switch
        {
            ("name", "desc")               => query.OrderByDescending(x => x.Resource.Name),
            ("name", _)                    => query.OrderBy(x => x.Resource.Name),
            ("resourcegroup", "desc")      => query.OrderByDescending(x => x.Resource.ResourceGroup).ThenByDescending(x => x.Resource.Name),
            ("resourcegroup", _)           => query.OrderBy(x => x.Resource.ResourceGroup).ThenBy(x => x.Resource.Name),
            ("location", "desc")           => query.OrderByDescending(x => x.Resource.Location).ThenByDescending(x => x.Resource.Name),
            ("location", _)                => query.OrderBy(x => x.Resource.Location).ThenBy(x => x.Resource.Name),
            ("estimatedmonthlycost", "desc") => query.OrderByDescending(x => x.Cost == null ? (decimal?)null : x.Cost.EstimatedMonthlyCost).ThenBy(x => x.Resource.Name),
            ("estimatedmonthlycost", _)    => query.OrderBy(x => x.Cost == null ? (decimal?)null : x.Cost.EstimatedMonthlyCost).ThenBy(x => x.Resource.Name),
            ("expiresat", "desc")          => query.OrderByDescending(x => x.Resource.ExpiresAt).ThenBy(x => x.Resource.Name),
            ("expiresat", _)               => query.OrderBy(x => x.Resource.ExpiresAt).ThenBy(x => x.Resource.Name),
            (_, "desc")                    => query.OrderByDescending(x => x.Resource.ResourceTypeFriendly).ThenByDescending(x => x.Resource.Name),
            _                              => query.OrderBy(x => x.Resource.ResourceTypeFriendly).ThenBy(x => x.Resource.Name),
        };

        var page = await query
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        // Deleted resources are absent from vw_ResourceCostSummary — compute their last-30-day
        // cost directly from ResourceDailyCosts so the per-resource figure is accurate.
        var deletedArmIds = page
            .Where(x => x.Resource.DeletedAt != null)
            .Select(x => x.Resource.ArmResourceId)
            .ToList();

        var deletedCosts = new Dictionary<string, (decimal Total, string? Currency)>();
        if (deletedArmIds.Count > 0)
        {
            var costCutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-29));
            var costRows = await dbContext.ResourceDailyCosts
                .Where(c => deletedArmIds.Contains(c.ResourceArmId) && c.Date >= costCutoff)
                .GroupBy(c => c.ResourceArmId)
                .Select(g => new { ArmId = g.Key, Total = g.Sum(c => c.Cost), Currency = g.Max(c => c.Currency) })
                .ToListAsync(cancellationToken);
            deletedCosts = costRows.ToDictionary(r => r.ArmId, r => (r.Total, r.Currency));
        }

        var pageTags = await FetchVisibleTagsAsync(page.Select(x => x.Resource.ArmResourceId).ToList(), cancellationToken);

        var results = page.Select(x =>
        {
            var tags = TagsFor(pageTags, x.Resource.ArmResourceId);
            if (x.Resource.DeletedAt != null && deletedCosts.TryGetValue(x.Resource.ArmResourceId, out var dc))
                return new ResourceWithCost(x.Resource, null, null, dc.Total > 0 ? dc.Total : null, dc.Currency, tags);
            return new ResourceWithCost(x.Resource, x.Cost?.AvgDailyCost, x.Cost?.EstimatedMonthlyCost, x.Cost?.Last30DayCost, x.Cost?.Currency, tags);
        }).ToList();

        return (results, total);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResourceTypeSummary>> GetResourceTypeSummariesAsync(
        Guid? tenancyId = null, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cacheKey = BuildCacheKey("resource-types", tenancyId, allowedTenancyIds);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<ResourceTypeSummary>? cached))
            return cached!;

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;

        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            resourceQuery = resourceQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        // Single LEFT JOIN: fetches resource columns and cost data in one round-trip,
        // eliminating the previous two-query pattern (load all resources, then IN-clause fetch of costs).
        var rows = await (
            from r in resourceQuery
            join c in dbContext.ResourceCostSummaries
                on r.ArmResourceId equals c.ResourceArmId into costJoin
            from cost in costJoin.DefaultIfEmpty()
            select new
            {
                r.ArmResourceType,
                r.ResourceTypeFriendly,
                r.ArmResourceId,
                EstimatedMonthlyCost = cost != null ? (decimal?)cost.EstimatedMonthlyCost : null,
                Currency = cost != null ? cost.Currency : null
            }
        ).ToListAsync(cancellationToken);

        var result = rows
            .GroupBy(r => new { r.ArmResourceType, r.ResourceTypeFriendly })
            .Select(g =>
            {
                var withCost = g.Where(r => r.EstimatedMonthlyCost.HasValue).ToList();
                return new ResourceTypeSummary(
                    g.Key.ArmResourceType,
                    g.Key.ResourceTypeFriendly,
                    g.Count(),
                    withCost.Count > 0 ? withCost.Sum(r => r.EstimatedMonthlyCost!.Value) : 0m,
                    withCost.FirstOrDefault()?.Currency);
            })
            .OrderByDescending(t => t.TotalMonthlyCost)
            .ThenByDescending(t => t.Count)
            .ToList();

        cache.Set<IReadOnlyList<ResourceTypeSummary>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResourceGroupSummary>> GetResourceGroupSummariesAsync(
        string? subscriptionId = null,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cacheKey = BuildCacheKey("resource-groups", tenancyId, allowedTenancyIds, subscriptionId);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<ResourceGroupSummary>? cached))
            return cached!;

        IQueryable<AzureResourceBase> resourcesBaseQuery = dbContext.AllResources;

        if (!string.IsNullOrWhiteSpace(subscriptionId))
            resourcesBaseQuery = resourcesBaseQuery.Where(r => r.SubscriptionId == subscriptionId);

        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            resourcesBaseQuery = resourcesBaseQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourcesBaseQuery = resourcesBaseQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        // Single LEFT JOIN: fetches resource columns and cost data in one round-trip,
        // eliminating the previous two-query pattern (load all resources, then IN-clause fetch of costs).
        var rows = await (
            from r in resourcesBaseQuery
            join c in dbContext.ResourceCostSummaries
                on r.ArmResourceId equals c.ResourceArmId into costJoin
            from cost in costJoin.DefaultIfEmpty()
            select new
            {
                r.ResourceGroup,
                r.ResourceGroupId,
                r.SubscriptionId,
                r.SubscriptionName,
                r.ArmResourceId,
                EstimatedMonthlyCost = cost != null ? (decimal?)cost.EstimatedMonthlyCost : null,
                Last30DayCost        = cost != null ? (decimal?)cost.Last30DayCost        : null,
                Currency = cost != null ? cost.Currency : null
            }
        ).ToListAsync(cancellationToken);

        var result = rows
            .GroupBy(r => new { r.ResourceGroupId, r.SubscriptionId, r.SubscriptionName })
            .Select(g =>
            {
                // Pick the name used by the most resources — handles ARM returning mixed-case
                // names across resources in the same RG (e.g. "actr-hosting" vs "ACtR-Hosting").
                var canonicalName = g
                    .GroupBy(r => r.ResourceGroup, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(ng => ng.Count())
                    .First().Key;
                var withCost = g.Where(r => r.EstimatedMonthlyCost.HasValue).ToList();
                return new ResourceGroupSummary(
                    canonicalName,
                    g.Key.SubscriptionId,
                    g.Key.SubscriptionName,
                    g.Count(),
                    withCost.Count > 0 ? withCost.Sum(r => r.EstimatedMonthlyCost!.Value) : null,
                    withCost.Count > 0 ? withCost.Sum(r => r.Last30DayCost ?? 0m)        : null,
                    withCost.FirstOrDefault()?.Currency);
            })
            .OrderBy(s => s.SubscriptionName)
            .ThenBy(s => s.ResourceGroup)
            .ToList();

        cache.Set<IReadOnlyList<ResourceGroupSummary>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    /// <inheritdoc />
    public async Task<ResourceWithCost?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var resource = await dbContext.AllResources
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (resource is null) return null;

        var costs = await FetchCostLookupAsync([resource.ArmResourceId], cancellationToken);
        var tags = await FetchVisibleTagsAsync([resource.ArmResourceId], cancellationToken);
        return ToResourceWithCost(resource, costs, tags);
    }

    /// <inheritdoc />
    public async Task<ResourceWithCost?> GetByArmResourceIdAsync(
        string armResourceId,
        CancellationToken cancellationToken = default)
    {
        var resource = await dbContext.AllResources
            .FirstOrDefaultAsync(r => r.ArmResourceId == armResourceId, cancellationToken);

        if (resource is null) return null;

        var costs = await FetchCostLookupAsync([resource.ArmResourceId], cancellationToken);
        var tags = await FetchVisibleTagsAsync([resource.ArmResourceId], cancellationToken);
        return ToResourceWithCost(resource, costs, tags);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CostHistoryPoint>> GetCostHistoryAsync(
        string armResourceId,
        int maxDays = 90,
        CancellationToken cancellationToken = default)
    {
        return await dbContext.ResourceDailyCosts
            .Where(c => c.ResourceArmId == armResourceId)
            .OrderBy(c => c.Date)
            .Take(maxDays)
            .Select(c => new CostHistoryPoint
            {
                Date     = c.Date,
                Cost     = c.Cost,
                Currency = c.Currency
            })
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(string SubscriptionId, decimal Total, string Currency)>> GetLast30DayCostsBySubscriptionAsync(
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-29));

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;
        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var armIds = await resourceQuery
            .Select(r => r.ArmResourceId)
            .ToListAsync(cancellationToken);

        if (armIds.Count == 0)
            return [];

        var rows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
            .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                  (c, r) => new { c.Cost, c.Currency, r.SubscriptionId })
            .GroupBy(x => x.SubscriptionId)
            .Select(g => new { SubscriptionId = g.Key, Total = g.Sum(x => x.Cost), Currency = g.Max(x => x.Currency) })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.SubscriptionId, r.Total, r.Currency ?? string.Empty)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(string SubscriptionId, string ResourceGroup, decimal Total, string Currency)>> GetLast30DayCostsByResourceGroupAsync(
        string? subscriptionId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-29));

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;
        if (!string.IsNullOrWhiteSpace(subscriptionId))
            resourceQuery = resourceQuery.Where(r => r.SubscriptionId == subscriptionId);
        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var armIds = await resourceQuery
            .Select(r => r.ArmResourceId)
            .ToListAsync(cancellationToken);

        if (armIds.Count == 0)
            return [];

        var rows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
            .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                  (c, r) => new { c.Cost, c.Currency, r.ResourceGroup, r.SubscriptionId })
            .GroupBy(x => new { x.SubscriptionId, x.ResourceGroup })
            .Select(g => new
            {
                g.Key.SubscriptionId,
                g.Key.ResourceGroup,
                Total    = g.Sum(x => x.Cost),
                Currency = g.Max(x => x.Currency)
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.SubscriptionId, r.ResourceGroup, r.Total, r.Currency ?? string.Empty)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CostHistoryPoint>> GetGroupedDailyCostHistoryAsync(
        string? subscriptionId = null,
        string? resourceGroup = null,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        int maxDays = 60,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cacheKey = BuildCacheKey("cost-history", tenancyId, allowedTenancyIds, subscriptionId, resourceGroup, maxDays.ToString());
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<CostHistoryPoint>? cached))
            return cached!;

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-maxDays));

        var armIdsQuery = dbContext.AllResources.AsQueryable();
        if (!string.IsNullOrWhiteSpace(subscriptionId))
            armIdsQuery = armIdsQuery.Where(r => r.SubscriptionId == subscriptionId);
        if (!string.IsNullOrWhiteSpace(resourceGroup))
            armIdsQuery = armIdsQuery.Where(r => r.ResourceGroup.ToLower() == resourceGroup.ToLower());
        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }
        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var armIds = await armIdsQuery
            .Select(r => r.ArmResourceId)
            .ToListAsync(cancellationToken);

        if (armIds.Count == 0)
        {
            cache.Set<IReadOnlyList<CostHistoryPoint>>(cacheKey, [], TimeSpan.FromMinutes(5));
            return [];
        }

        var rows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
            .GroupBy(c => c.Date)
            .Select(g => new
            {
                Date = g.Key,
                Cost = g.Sum(c => c.Cost),
                Currency = g.Select(c => c.Currency).FirstOrDefault()
            })
            .OrderBy(g => g.Date)
            .ToListAsync(cancellationToken);

        var result = rows.Select(r => new CostHistoryPoint
        {
            Date = r.Date,
            Cost = r.Cost,
            Currency = r.Currency ?? string.Empty
        }).ToList();

        cache.Set<IReadOnlyList<CostHistoryPoint>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<GroupedCostPoint>> GetGroupedCostHistoryAsync(
        string groupBy,
        string? subscriptionId = null,
        string? resourceGroup = null,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        int maxDays = 60,
        string? tagKey = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cacheKey = BuildCacheKey("grouped-cost-history", tenancyId, allowedTenancyIds, subscriptionId, resourceGroup, groupBy, maxDays.ToString(), tagKey ?? string.Empty);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<GroupedCostPoint>? cached))
            return cached!;

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-maxDays));

        // Build the scope filter on AllResources
        var armIdsQuery = dbContext.AllResources.AsQueryable();
        if (!string.IsNullOrWhiteSpace(subscriptionId))
            armIdsQuery = armIdsQuery.Where(r => r.SubscriptionId == subscriptionId);
        if (!string.IsNullOrWhiteSpace(resourceGroup))
            armIdsQuery = armIdsQuery.Where(r => r.ResourceGroup.ToLower() == resourceGroup.ToLower());
        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }
        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var armIds = await armIdsQuery
            .Select(r => r.ArmResourceId)
            .ToListAsync(cancellationToken);

        if (armIds.Count == 0)
        {
            cache.Set<IReadOnlyList<GroupedCostPoint>>(cacheKey, [], TimeSpan.FromMinutes(5));
            return [];
        }

        List<GroupedCostPoint> result;

        // Scope AzureSubscriptions to the current organisation's tenancies only.
        // Without this, a JOIN on SubscriptionId alone could match rows belonging to a
        // different Cirrova organisation that monitors the same Azure subscription.
        var orgSubs = allowedTenancyIds is { Count: > 0 }
            ? dbContext.AzureSubscriptions.Where(s => allowedTenancyIds.Contains(s.TenancyId))
            : dbContext.AzureSubscriptions;

        if (groupBy == "resourceGroup")
        {
            var rawRows = await dbContext.ResourceDailyCosts
                .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
                .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                    (c, r) => new { c.Date, c.Cost, c.Currency, r.ResourceGroup, r.ResourceGroupId })
                .ToListAsync(cancellationToken);

            // Group in memory so we can use ResourceGroupId (always lowercased) as the stable
            // key, merging RGs whose display name differs only in casing.
            result = rawRows
                .GroupBy(x => new { x.Date, x.ResourceGroupId })
                .Select(g => new GroupedCostPoint
                {
                    Date      = g.Key.Date,
                    GroupId   = g.Key.ResourceGroupId,
                    GroupName = g.GroupBy(x => x.ResourceGroup, StringComparer.OrdinalIgnoreCase)
                                 .OrderByDescending(ng => ng.Count())
                                 .First().Key,
                    Cost      = g.Sum(x => x.Cost),
                    Currency  = g.Select(x => x.Currency).FirstOrDefault() ?? string.Empty
                })
                .OrderBy(g => g.Date)
                .ToList();
        }
        else if (groupBy == "subscription")
        {
            var rows = await dbContext.ResourceDailyCosts
                .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
                .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                    (c, r) => new { c.Date, c.Cost, c.Currency, r.SubscriptionId })
                .Join(orgSubs, x => x.SubscriptionId, s => s.SubscriptionId,
                    (x, s) => new { x.Date, x.Cost, x.Currency, x.SubscriptionId, SubName = s.Name })
                .GroupBy(x => new { x.Date, x.SubscriptionId, x.SubName })
                .Select(g => new
                {
                    g.Key.Date,
                    GroupId   = g.Key.SubscriptionId,
                    GroupName = g.Key.SubName,
                    Cost      = g.Sum(x => x.Cost),
                    Currency  = g.Select(x => x.Currency).FirstOrDefault()
                })
                .OrderBy(g => g.Date)
                .ToListAsync(cancellationToken);

            result = rows.Select(r => new GroupedCostPoint
            {
                Date      = r.Date,
                GroupId   = r.GroupId,
                GroupName = r.GroupName,
                Cost      = r.Cost,
                Currency  = r.Currency ?? string.Empty
            }).ToList();
        }
        else if (groupBy == "resourceType")
        {
            var rows = await dbContext.ResourceDailyCosts
                .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
                .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                    (c, r) => new { c.Date, c.Cost, c.Currency, r.ArmResourceType, r.ResourceTypeFriendly })
                .GroupBy(x => new { x.Date, x.ArmResourceType, x.ResourceTypeFriendly })
                .Select(g => new
                {
                    g.Key.Date,
                    GroupId   = g.Key.ArmResourceType,
                    GroupName = g.Key.ResourceTypeFriendly,
                    Cost      = g.Sum(x => x.Cost),
                    Currency  = g.Select(x => x.Currency).FirstOrDefault()
                })
                .OrderBy(g => g.Date)
                .ToListAsync(cancellationToken);

            result = rows.Select(r => new GroupedCostPoint
            {
                Date      = r.Date,
                GroupId   = r.GroupId,
                GroupName = string.IsNullOrWhiteSpace(r.GroupName) ? r.GroupId : r.GroupName,
                Cost      = r.Cost,
                Currency  = r.Currency ?? string.Empty
            }).ToList();
        }
        else if (groupBy == "costCentre")
        {
            var armIdToTagValue = await GetTagValuesByArmIdAsync(
                dbContext.ResourceTags.Where(t => armIds.Contains(t.ArmResourceId)), tagKey ?? string.Empty, cancellationToken);

            if (armIdToTagValue.Count == 0)
            {
                cache.Set<IReadOnlyList<GroupedCostPoint>>(cacheKey, [], TimeSpan.FromMinutes(5));
                return [];
            }

            var taggedArmIds = armIdToTagValue.Keys.ToList();
            var costRows = await dbContext.ResourceDailyCosts
                .Where(c => taggedArmIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
                .Select(c => new { c.ResourceArmId, c.Date, c.Cost, c.Currency })
                .ToListAsync(cancellationToken);

            result = costRows
                .GroupBy(c => new { c.Date, TagValue = armIdToTagValue.TryGetValue(c.ResourceArmId, out var v) ? v : null })
                .Where(g => g.Key.TagValue is not null)
                .Select(g => new GroupedCostPoint
                {
                    Date      = g.Key.Date,
                    GroupId   = g.Key.TagValue!,
                    GroupName = g.Key.TagValue!,
                    Cost      = g.Sum(c => c.Cost),
                    Currency  = g.Select(c => c.Currency).FirstOrDefault() ?? string.Empty
                })
                .OrderBy(g => g.Date)
                .ToList();
        }
        else // tenancy
        {
            var rawRows = await dbContext.ResourceDailyCosts
                .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
                .Join(dbContext.AllResources, c => c.ResourceArmId, r => r.ArmResourceId,
                    (c, r) => new { c.Date, c.Cost, c.Currency, r.SubscriptionId })
                .Join(orgSubs, x => x.SubscriptionId, s => s.SubscriptionId,
                    (x, s) => new { x.Date, x.Cost, x.Currency, TenancyId = s.TenancyId })
                .Join(dbContext.AzureTenancies, x => x.TenancyId, t => t.Id,
                    (x, t) => new { x.Date, x.Cost, x.Currency, TenancyId = t.Id, TenancyName = t.Name })
                .ToListAsync(cancellationToken);

            // Group in memory by (Date, TenancyName) so that any duplicate tenancy records
            // sharing the same display name are merged into a single series.
            result = rawRows
                .GroupBy(x => new { x.Date, x.TenancyName })
                .Select(g => new GroupedCostPoint
                {
                    Date      = g.Key.Date,
                    GroupId   = g.OrderBy(x => x.TenancyId).First().TenancyId.ToString(),
                    GroupName = g.Key.TenancyName,
                    Cost      = g.Sum(x => x.Cost),
                    Currency  = g.Select(x => x.Currency).FirstOrDefault() ?? string.Empty
                })
                .OrderBy(g => g.Date)
                .ToList();
        }

        cache.Set<IReadOnlyList<GroupedCostPoint>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(DateOnly Date, int Count)>> GetResourceCountHistoryAsync(
        string? subscriptionId = null,
        string? resourceGroup = null,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        int days = 8,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-days));

        var armIdsQuery = dbContext.AllResources.AsQueryable();
        if (!string.IsNullOrWhiteSpace(subscriptionId))
            armIdsQuery = armIdsQuery.Where(r => r.SubscriptionId == subscriptionId);
        if (!string.IsNullOrWhiteSpace(resourceGroup))
            armIdsQuery = armIdsQuery.Where(r => r.ResourceGroup.ToLower() == resourceGroup.ToLower());
        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }
        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            armIdsQuery = armIdsQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var armIds = await armIdsQuery
            .Select(r => r.ArmResourceId)
            .ToListAsync(cancellationToken);

        if (armIds.Count == 0) return [];

        var rows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= cutoff)
            .GroupBy(c => c.Date)
            .Select(g => new { Date = g.Key, Count = g.Count() })
            .OrderBy(g => g.Date)
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.Date, r.Count)).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetDistinctTagsAsync(
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return new Dictionary<string, IReadOnlyList<string>>();

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;

        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            resourceQuery = resourceQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var pairs = await dbContext.ResourceTags
            .Where(t => resourceQuery.Select(r => r.ArmResourceId).Contains(t.ArmResourceId)
                        && !t.Key.StartsWith(ResourceTagParser.HiddenTagPrefix))
            .Select(t => new { t.Key, t.Value })
            .Distinct()
            .ToListAsync(cancellationToken);

        var result = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in pairs.Select(p => (p.Key, p.Value)))
        {
            if (!result.TryGetValue(key, out var values))
            {
                values = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                result[key] = values;
            }
            if (!string.IsNullOrEmpty(value))
                values.Add(value);
        }

        return result.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                kv => kv.Key,
                kv => (IReadOnlyList<string>)kv.Value.ToList(),
                StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<CostBreakdown> GetCostBreakdownAsync(
        DateOnly from, DateOnly to,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        string? subscriptionId = null,
        string? resourceGroup = null,
        string? tagKey = null,
        string? tagValue = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return new CostBreakdown(from, to, 0m, null, [], [], [], []);

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;

        if (!string.IsNullOrWhiteSpace(subscriptionId))
            resourceQuery = resourceQuery.Where(r => r.SubscriptionId == subscriptionId);
        if (!string.IsNullOrWhiteSpace(resourceGroup))
            resourceQuery = resourceQuery.Where(r => r.ResourceGroup.ToLower() == resourceGroup.ToLower());

        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            resourceQuery = resourceQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        // Key and value comparisons are case-insensitive (column collation).
        if (!string.IsNullOrWhiteSpace(tagKey))
        {
            var key = tagKey.Trim();
            var value = string.IsNullOrWhiteSpace(tagValue) ? null : tagValue.Trim();
            resourceQuery = resourceQuery.Where(r => dbContext.ResourceTags.Any(t =>
                t.ArmResourceId == r.ArmResourceId && t.Key == key && (value == null || t.Value == value)));
        }

        var resources = await resourceQuery
            .Select(r => new
            {
                StableId = r.Id.ToString(),
                r.Name,
                r.ArmResourceId,
                r.SubscriptionId,
                r.SubscriptionName,
                r.ResourceGroup,
                r.ResourceGroupId,
                r.ArmResourceType,
                r.ResourceTypeFriendly
            })
            .ToListAsync(cancellationToken);

        if (resources.Count == 0)
            return new CostBreakdown(from, to, 0m, null, [], [], [], []);

        var armIds = resources.Select(r => r.ArmResourceId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var resourceMap = resources
            .GroupBy(r => r.ArmResourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var costRows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= from && c.Date <= to)
            .Select(c => new { c.ResourceArmId, c.Cost, c.Currency })
            .ToListAsync(cancellationToken);

        if (costRows.Count == 0)
            return new CostBreakdown(from, to, 0m, null, [], [], [], []);

        var currency = costRows.Select(c => c.Currency).FirstOrDefault(c => !string.IsNullOrEmpty(c));
        var totalCost = costRows.Sum(c => c.Cost);

        // Group by subscription (omit when already scoped to a single subscription)
        IReadOnlyList<CostBreakdownItem> bySub = !string.IsNullOrWhiteSpace(subscriptionId)
            ? []
            : costRows
                .GroupBy(c => resourceMap.TryGetValue(c.ResourceArmId, out var r) ? r.SubscriptionId : null)
                .Where(g => g.Key is not null)
                .Select(g =>
                {
                    var sub = resourceMap.Values.FirstOrDefault(r => r.SubscriptionId == g.Key);
                    return new CostBreakdownItem(sub?.SubscriptionName ?? g.Key!, g.Key, g.Sum(c => c.Cost), currency);
                })
                .OrderByDescending(x => x.Cost)
                .ToList();

        // Group by resource group (omit when already scoped to a single RG).
        // Group on ResourceGroupId (GUID) to avoid duplicates from ARM returning the same RG
        // name in mixed casing across different resources.
        IReadOnlyList<CostBreakdownItem> byRg = !string.IsNullOrWhiteSpace(resourceGroup)
            ? []
            : costRows
                .GroupBy(c => resourceMap.TryGetValue(c.ResourceArmId, out var r) ? r.ResourceGroupId : null)
                .Where(g => !string.IsNullOrEmpty(g.Key))
                .Select(g =>
                {
                    var members = g
                        .Select(c => resourceMap.TryGetValue(c.ResourceArmId, out var r) ? r : null)
                        .Where(r => r is not null)
                        .ToList();
                    // Pick the name used by the most resources in this RG
                    var canonicalName = members
                        .GroupBy(r => r!.ResourceGroup, StringComparer.OrdinalIgnoreCase)
                        .OrderByDescending(ng => ng.Count())
                        .First().Key;
                    var subId = members.FirstOrDefault()?.SubscriptionId;
                    return new CostBreakdownItem(canonicalName, subId, g.Sum(c => c.Cost), currency);
                })
                .OrderByDescending(x => x.Cost)
                .ToList();

        // Group by resource type
        var byType = costRows
            .GroupBy(c => resourceMap.TryGetValue(c.ResourceArmId, out var r) ? r.ArmResourceType : null)
            .Where(g => !string.IsNullOrEmpty(g.Key))
            .Select(g =>
            {
                var friendly = resourceMap.Values.FirstOrDefault(r => r.ArmResourceType == g.Key)?.ResourceTypeFriendly;
                return new CostBreakdownItem(
                    string.IsNullOrEmpty(friendly) ? g.Key!.Split('/').Last() : friendly,
                    g.Key,
                    g.Sum(c => c.Cost),
                    currency);
            })
            .OrderByDescending(x => x.Cost)
            .ToList();

        // Individual resources — only when scoped to a resource group
        IReadOnlyList<CostBreakdownItem> byResource = string.IsNullOrWhiteSpace(resourceGroup)
            ? []
            : costRows
                .GroupBy(c => c.ResourceArmId)
                .Select(g =>
                {
                    resourceMap.TryGetValue(g.Key, out var r);
                    return new CostBreakdownItem(
                        r?.Name ?? g.Key.Split('/').Last(),
                        r?.StableId,
                        g.Sum(c => c.Cost),
                        currency);
                })
                .OrderByDescending(x => x.Cost)
                .Take(20)
                .ToList();

        return new CostBreakdown(from, to, totalCost, currency, bySub, byRg, byType, byResource);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<CostCentreSummary>> GetCostCentreBreakdownAsync(
        string tagKey,
        DateOnly from, DateOnly to,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default)
    {
        if (allowedTenancyIds is not null && allowedTenancyIds.Count == 0)
            return [];

        IQueryable<AzureResourceBase> resourceQuery = dbContext.AllResources;

        if (tenancyId.HasValue)
        {
            var subIds = await dbContext.AzureSubscriptions
                .Where(s => s.TenancyId == tenancyId.Value)
                .Select(s => s.SubscriptionId)
                .ToListAsync(cancellationToken);
            resourceQuery = resourceQuery.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (allowedTenancyIds is not null)
        {
            var allowedSubIds = await GetAllowedSubscriptionIdsAsync(allowedTenancyIds, cancellationToken);
            resourceQuery = resourceQuery.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        var resourceArmIds = resourceQuery.Select(r => r.ArmResourceId);
        var armIdToTagValue = await GetTagValuesByArmIdAsync(
            dbContext.ResourceTags.Where(t => resourceArmIds.Contains(t.ArmResourceId)), tagKey, cancellationToken);

        if (armIdToTagValue.Count == 0)
            return [];

        var armIds = armIdToTagValue.Keys.ToList();
        var costRows = await dbContext.ResourceDailyCosts
            .Where(c => armIds.Contains(c.ResourceArmId) && c.Date >= from && c.Date <= to)
            .Select(c => new { c.ResourceArmId, c.Cost, c.Currency })
            .ToListAsync(cancellationToken);

        var currency = costRows.Select(c => c.Currency).FirstOrDefault(c => !string.IsNullOrEmpty(c));

        // Count resources per tag value (not just those with costs)
        var resourceCounts = armIdToTagValue
            .GroupBy(kv => kv.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        // Group costs by tag value
        var costByTagValue = costRows
            .GroupBy(c => armIdToTagValue.TryGetValue(c.ResourceArmId, out var v) ? v : null)
            .Where(g => g.Key is not null)
            .ToDictionary(g => g.Key!, g => g.Sum(c => c.Cost), StringComparer.OrdinalIgnoreCase);

        return resourceCounts.Keys
            .Select(tagValue => new CostCentreSummary(
                tagValue,
                resourceCounts[tagValue],
                costByTagValue.TryGetValue(tagValue, out var cost) ? cost : 0m,
                currency))
            .OrderByDescending(s => s.TotalCost)
            .ThenBy(s => s.TagValue)
            .ToList();
    }

    public async Task<IReadOnlyDictionary<string, Guid>> GetIdsByArmIdsAsync(
        IEnumerable<string> armIds,
        CancellationToken cancellationToken = default)
    {
        var ids = armIds.ToList();
        var rows = await dbContext.AllResources
            .Where(r => ids.Contains(r.ArmResourceId))
            .Select(r => new { r.ArmResourceId, r.Id })
            .ToListAsync(cancellationToken);

        // The same ARM ID can appear under multiple tenancies; take the first match per ID.
        return rows
            .GroupBy(r => r.ArmResourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyDictionary<string, Dictionary<string, string>>> GetTagsByArmIdsAsync(
        IEnumerable<string> armIds,
        CancellationToken cancellationToken = default) =>
        await FetchVisibleTagsAsync(armIds.Distinct(StringComparer.OrdinalIgnoreCase).ToList(), cancellationToken);

    /// <inheritdoc />
    public async Task<bool> AnyExistForSubscriptionsAsync(
        IReadOnlyList<string> subscriptionIds,
        CancellationToken cancellationToken = default)
    {
        if (subscriptionIds.Count == 0) return false;
        return await dbContext.AllResources
            .AnyAsync(r => subscriptionIds.Contains(r.SubscriptionId), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> MarkDeletedAsync(
        string subscriptionId,
        IEnumerable<string> activeArmIds,
        CancellationToken cancellationToken = default)
    {
        var activeSet = activeArmIds.ToHashSet(StringComparer.OrdinalIgnoreCase);

        // The global query filter already excludes previously-deleted resources, so this
        // only returns currently-active resources that have disappeared from Azure.
        var allActiveForSub = await dbContext.AllResources
            .Where(r => r.SubscriptionId == subscriptionId)
            .ToListAsync(cancellationToken);

        var toDelete = allActiveForSub
            .Where(r => !activeSet.Contains(r.ArmResourceId))
            .ToList();

        if (toDelete.Count == 0) return [];

        var now = DateTime.UtcNow;
        foreach (var resource in toDelete)
        {
            resource.DeletedAt = now;
            UpdateInConcreteSet(resource);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var r in toDelete)
            dbContext.Entry(r).State = EntityState.Detached;

        // Tag rows are kept so a deleted resource still shows its last-known tags. Tag queries
        // reach ResourceTags through the active-resource set, so it drops out of tag reporting.
        return toDelete.Select(r => r.ArmResourceId).ToList();
    }

    /// <inheritdoc />
    public async Task<int> PurgeDailyCostsOlderThanAsync(
        Guid organisationId, DateOnly cutoff, CancellationToken cancellationToken = default)
    {
        var orgTenancyIds = dbContext.AzureTenancies
            .Where(t => t.OrganisationId == organisationId)
            .Select(t => t.Id);

        var orgSubscriptionIds = dbContext.AzureSubscriptions
            .Where(s => orgTenancyIds.Contains(s.TenancyId))
            .Select(s => s.SubscriptionId);

        var orgResourceArmIds = dbContext.AllResources
            .Where(r => orgSubscriptionIds.Contains(r.SubscriptionId))
            .Select(r => r.ArmResourceId);

        return await dbContext.ResourceDailyCosts
            .Where(c => c.Date < cutoff && orgResourceArmIds.Contains(c.ResourceArmId))
            .ExecuteDeleteAsync(cancellationToken);
    }

    // -------------------------------------------------------------------------
    // Private helpers
    // -------------------------------------------------------------------------

    /// <summary>
    /// Maps ARM resource ID to the value of <paramref name="tagKey"/> for the given tag rows,
    /// skipping blank values. The key comparison is case-insensitive (column collation).
    /// </summary>
    private static async Task<Dictionary<string, string>> GetTagValuesByArmIdAsync(
        IQueryable<ResourceTag> tags, string tagKey, CancellationToken ct)
    {
        var rows = await tags
            .Where(t => t.Key == tagKey && t.Value.Trim() != "")
            .Select(t => new { t.ArmResourceId, t.Value })
            .ToListAsync(ct);

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
            result.TryAdd(row.ArmResourceId, row.Value);
        return result;
    }

    /// <summary>
    /// Brings the <c>ResourceTags</c> rows for a just-saved batch of resources in line with
    /// the tags collected from Azure. Resources whose tag set is unchanged are not touched; for those
    /// that changed, all of their tag rows are replaced.
    /// </summary>
    private async Task SyncTagsAsync(IReadOnlyList<AzureResourceBase> batch, CancellationToken ct)
    {
        var desired = new Dictionary<string, IReadOnlyList<KeyValuePair<string, string>>>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in batch)
            desired[resource.ArmResourceId] = ResourceTagParser.Normalise(resource.CollectedTags);
        if (desired.Count == 0) return;

        var ids = desired.Keys.ToList();
        var existingRows = await dbContext.ResourceTags
            .AsNoTracking()
            .Where(t => ids.Contains(t.ArmResourceId))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToListAsync(ct);

        var existing = existingRows
            .GroupBy(t => t.ArmResourceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(t => t.Key, t => t.Value, StringComparer.OrdinalIgnoreCase),
                StringComparer.OrdinalIgnoreCase);

        var changed = new List<string>();
        foreach (var (armId, tags) in desired)
        {
            existing.TryGetValue(armId, out var current);
            var currentCount = current?.Count ?? 0;

            // Keys compare case-insensitively (as in Azure); values compare exactly so a
            // change of case in a value is picked up.
            var same = tags.Count == currentCount &&
                       tags.All(t => current is not null &&
                                     current.TryGetValue(t.Key, out var v) &&
                                     string.Equals(v, t.Value, StringComparison.Ordinal));
            if (!same) changed.Add(armId);
        }

        if (changed.Count == 0) return;

        await dbContext.ResourceTags
            .Where(t => changed.Contains(t.ArmResourceId))
            .ExecuteDeleteAsync(ct);

        foreach (var armId in changed)
        {
            foreach (var (key, value) in desired[armId])
                dbContext.ResourceTags.Add(new ResourceTag { ArmResourceId = armId, Key = key, Value = value });
        }

        await dbContext.SaveChangesAsync(ct);

        foreach (var entry in dbContext.ChangeTracker.Entries<ResourceTag>().ToList())
            entry.State = EntityState.Detached;
    }

    /// <summary>
    /// Calls <see cref="DbContext.SaveChangesAsync"/> and, when a
    /// <see cref="DbUpdateConcurrencyException"/> is thrown (UPDATE found 0 rows — the row
    /// disappeared between our existence check and the save, e.g. due to a concurrent
    /// collection run), retries the affected entries as INSERTs so the data is not lost.
    /// </summary>
    private async Task SaveBatchAsync(CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            logger.LogWarning(
                "BulkUpsert: {Count} resource(s) had UPDATE find 0 rows (concurrent modification) — retrying as INSERT",
                ex.Entries.Count);

            foreach (var entry in ex.Entries)
            {
                // The row no longer exists; switch to Added so EF issues an INSERT.
                // Assign a fresh surrogate GUID so we don't collide on the unique Id index
                // in the unlikely event the row was re-created by another process.
                entry.Property(nameof(AzureResourceBase.Id)).CurrentValue = Guid.NewGuid();
                entry.State = EntityState.Added;
            }

            await dbContext.SaveChangesAsync(ct);
        }
    }

    private static string BuildCacheKey(string method, Guid? tenancyId, IReadOnlyList<Guid>? allowedIds, params string?[] extras)
    {
        var tenancy = tenancyId?.ToString() ?? "*";
        var allowed = allowedIds is null ? "*" : string.Join(",", allowedIds.Select(id => id.ToString()).OrderBy(s => s));
        var parts = new List<string> { "cirrova", method, tenancy, allowed };
        parts.AddRange(extras.Select(e => e ?? "*"));
        return string.Join(":", parts);
    }

    private async Task<List<string>> GetAllowedSubscriptionIdsAsync(
        IReadOnlyList<Guid> allowedTenancyIds,
        CancellationToken ct)
    {
        return await dbContext.AzureSubscriptions
            .Where(s => allowedTenancyIds.Contains(s.TenancyId))
            .Select(s => s.SubscriptionId)
            .ToListAsync(ct);
    }

    private async Task<Dictionary<string, ResourceCostSummary>> FetchCostLookupAsync(
        IEnumerable<string> armResourceIds,
        CancellationToken ct)
    {
        var ids = armResourceIds.ToList();
        return await dbContext.ResourceCostSummaries
            .Where(c => ids.Contains(c.ResourceArmId))
            .ToDictionaryAsync(c => c.ResourceArmId, StringComparer.OrdinalIgnoreCase, ct);
    }

    private static ResourceWithCost ToResourceWithCost(
        AzureResourceBase resource,
        Dictionary<string, ResourceCostSummary> costs,
        Dictionary<string, Dictionary<string, string>> tags)
    {
        costs.TryGetValue(resource.ArmResourceId, out var cost);
        return new ResourceWithCost(
            resource,
            cost?.AvgDailyCost,
            cost?.EstimatedMonthlyCost,
            cost?.Last30DayCost,
            cost?.Currency,
            TagsFor(tags, resource.ArmResourceId));
    }

    /// <summary>
    /// Displayable tags for the given resources, keyed by ARM resource ID. Azure-internal hidden
    /// tags are stored but stripped here, at the point of display.
    /// </summary>
    private async Task<Dictionary<string, Dictionary<string, string>>> FetchVisibleTagsAsync(
        IReadOnlyList<string> armIds, CancellationToken ct)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        if (armIds.Count == 0) return result;

        var rows = await dbContext.ResourceTags
            .AsNoTracking()
            .Where(t => armIds.Contains(t.ArmResourceId) && !t.Key.StartsWith(ResourceTagParser.HiddenTagPrefix))
            .Select(t => new { t.ArmResourceId, t.Key, t.Value })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            if (!result.TryGetValue(row.ArmResourceId, out var tags))
                result[row.ArmResourceId] = tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            tags.TryAdd(row.Key, row.Value);
        }
        return result;
    }

    private static IReadOnlyDictionary<string, string> TagsFor(
        Dictionary<string, Dictionary<string, string>> tags, string armResourceId) =>
        tags.TryGetValue(armResourceId, out var found) ? found : new Dictionary<string, string>();

    /// <summary>
    /// Returns (ArmResourceId, DbId) pairs for the subset of <paramref name="ids"/> that
    /// already exist in the concrete table that owns resources of <paramref name="concreteType"/>.
    /// The DbId is needed to patch incoming entities before calling EF's Update(), which
    /// generates UPDATE … WHERE Id = @pk and requires the correct existing primary key.
    /// </summary>
    /// <remarks>
    /// Uses <c>IgnoreQueryFilters()</c> so previously-deleted rows are visible here —
    /// a resource that was marked deleted and has reappeared in Azure must be treated as
    /// an UPDATE (clearing <c>DeletedAt</c>) rather than triggering a PK conflict on INSERT.
    /// </remarks>
    private Task<List<(string ArmId, Guid DbId)>> QueryConcreteIdsAsync(
        Type concreteType, List<string> ids, CancellationToken ct)
    {
        if (concreteType == typeof(VirtualMachineResource))
            return dbContext.VirtualMachines.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(VirtualMachineScaleSetResource))
            return dbContext.VirtualMachineScaleSets.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(ManagedDiskResource))
            return dbContext.ManagedDisks.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(DiskSnapshotResource))
            return dbContext.DiskSnapshots.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(StorageAccountResource))
            return dbContext.StorageAccounts.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(LogAnalyticsWorkspaceResource))
            return dbContext.LogAnalyticsWorkspaces.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(RecoveryServicesVaultResource))
            return dbContext.RecoveryServicesVaults.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(BackupVaultResource))
            return dbContext.BackupVaults.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(AppServicePlanResource))
            return dbContext.AppServicePlans.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(AppServiceResource))
            return dbContext.AppServices.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(LogicAppResource))
            return dbContext.LogicApps.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(FrontDoorResource))
            return dbContext.FrontDoors.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(PublicIpAddressResource))
            return dbContext.PublicIpAddresses.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(PrivateEndpointResource))
            return dbContext.PrivateEndpoints.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(SqlDatabaseResource))
            return dbContext.SqlDatabases.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(RedisCacheResource))
            return dbContext.RedisCaches.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(CognitiveServicesResource))
            return dbContext.CognitiveServicesAccounts.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(KustoClusterResource))
            return dbContext.KustoClusters.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(FunctionAppResource))
            return dbContext.FunctionApps.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(AksClusterResource))
            return dbContext.AksClusters.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
        if (concreteType == typeof(CosmosDbAccountResource))
            return dbContext.CosmosDbAccounts.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);

        // GenericAzureResource and any unrecognised type
        return dbContext.Resources.IgnoreQueryFilters().Where(r => ids.Contains(r.ArmResourceId)).Select(r => new ValueTuple<string, Guid>(r.ArmResourceId, r.Id)).ToListAsync(ct);
    }

    private void AddToConcreteSet(AzureResourceBase resource)
    {
        switch (resource)
        {
            case VirtualMachineResource vm:
                dbContext.VirtualMachines.Add(vm);
                break;
            case VirtualMachineScaleSetResource vmss:
                dbContext.VirtualMachineScaleSets.Add(vmss);
                break;
            case ManagedDiskResource disk:
                dbContext.ManagedDisks.Add(disk);
                break;
            case DiskSnapshotResource snap:
                dbContext.DiskSnapshots.Add(snap);
                break;
            case StorageAccountResource sa:
                dbContext.StorageAccounts.Add(sa);
                break;
            case LogAnalyticsWorkspaceResource law:
                dbContext.LogAnalyticsWorkspaces.Add(law);
                break;
            case RecoveryServicesVaultResource rsv:
                dbContext.RecoveryServicesVaults.Add(rsv);
                break;
            case BackupVaultResource bv:
                dbContext.BackupVaults.Add(bv);
                break;
            case AppServicePlanResource asp:
                dbContext.AppServicePlans.Add(asp);
                break;
            case AppServiceResource appService:
                dbContext.AppServices.Add(appService);
                break;
            case LogicAppResource la:
                dbContext.LogicApps.Add(la);
                break;
            case FrontDoorResource fd:
                dbContext.FrontDoors.Add(fd);
                break;
            case PublicIpAddressResource pip:
                dbContext.PublicIpAddresses.Add(pip);
                break;
            case PrivateEndpointResource pe:
                dbContext.PrivateEndpoints.Add(pe);
                break;
            case SqlDatabaseResource sqlDb:
                dbContext.SqlDatabases.Add(sqlDb);
                break;
            case RedisCacheResource redis:
                dbContext.RedisCaches.Add(redis);
                break;
            case CognitiveServicesResource cog:
                dbContext.CognitiveServicesAccounts.Add(cog);
                break;
            case KustoClusterResource kusto:
                dbContext.KustoClusters.Add(kusto);
                break;
            case FunctionAppResource func:
                dbContext.FunctionApps.Add(func);
                break;
            case AksClusterResource aks:
                dbContext.AksClusters.Add(aks);
                break;
            case CosmosDbAccountResource cosmos:
                dbContext.CosmosDbAccounts.Add(cosmos);
                break;
            case GenericAzureResource generic:
                dbContext.Resources.Add(generic);
                break;
            default:
                dbContext.AllResources.Add(resource);
                break;
        }
    }

    private void UpdateInConcreteSet(AzureResourceBase resource)
    {
        switch (resource)
        {
            case VirtualMachineResource vm:
                dbContext.VirtualMachines.Update(vm);
                break;
            case VirtualMachineScaleSetResource vmss:
                dbContext.VirtualMachineScaleSets.Update(vmss);
                break;
            case ManagedDiskResource disk:
                dbContext.ManagedDisks.Update(disk);
                break;
            case DiskSnapshotResource snap:
                dbContext.DiskSnapshots.Update(snap);
                break;
            case StorageAccountResource sa:
                dbContext.StorageAccounts.Update(sa);
                break;
            case LogAnalyticsWorkspaceResource law:
                dbContext.LogAnalyticsWorkspaces.Update(law);
                break;
            case RecoveryServicesVaultResource rsv:
                dbContext.RecoveryServicesVaults.Update(rsv);
                break;
            case BackupVaultResource bv:
                dbContext.BackupVaults.Update(bv);
                break;
            case AppServicePlanResource asp:
                dbContext.AppServicePlans.Update(asp);
                break;
            case AppServiceResource appService:
                dbContext.AppServices.Update(appService);
                break;
            case LogicAppResource la:
                dbContext.LogicApps.Update(la);
                break;
            case FrontDoorResource fd:
                dbContext.FrontDoors.Update(fd);
                break;
            case PublicIpAddressResource pip:
                dbContext.PublicIpAddresses.Update(pip);
                break;
            case PrivateEndpointResource pe:
                dbContext.PrivateEndpoints.Update(pe);
                break;
            case SqlDatabaseResource sqlDb:
                dbContext.SqlDatabases.Update(sqlDb);
                break;
            case RedisCacheResource redis:
                dbContext.RedisCaches.Update(redis);
                break;
            case CognitiveServicesResource cog:
                dbContext.CognitiveServicesAccounts.Update(cog);
                break;
            case KustoClusterResource kusto:
                dbContext.KustoClusters.Update(kusto);
                break;
            case FunctionAppResource func:
                dbContext.FunctionApps.Update(func);
                break;
            case AksClusterResource aks:
                dbContext.AksClusters.Update(aks);
                break;
            case CosmosDbAccountResource cosmos:
                dbContext.CosmosDbAccounts.Update(cosmos);
                break;
            case GenericAzureResource generic:
                dbContext.Resources.Update(generic);
                break;
            default:
                dbContext.AllResources.Update(resource);
                break;
        }
    }
}
