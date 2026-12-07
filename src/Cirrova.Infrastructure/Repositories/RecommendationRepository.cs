using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Cirrova.Infrastructure.Repositories;

public class RecommendationRepository(CirrovaDbContext db, IMemoryCache cache) : IRecommendationRepository
{
    public async Task<(IReadOnlyList<Recommendation> Items, int Total)> GetFilteredAsync(
        RecommendationFilter filter, int skip, int take, CancellationToken ct = default)
    {
        var query = BuildQuery(filter);

        var total = await query.CountAsync(ct);
        var items = await ApplySort(query, filter.SortBy, filter.SortDescending)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<RecommendationCategorySummary>> GetCategorySummariesAsync(
        RecommendationFilter filter, CancellationToken ct = default)
    {
        var cacheKey = BuildCacheKey("recommendation-category-summary", filter);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<RecommendationCategorySummary>? cached))
            return cached!;

        // Force IncludeDismissed=false for summaries regardless of the filter
        var summaryFilter = filter with { IncludeDismissed = false };
        var query = BuildQuery(summaryFilter);

        var groups = await query
            .GroupBy(r => new { r.Category, r.Currency })
            .Select(g => new
            {
                g.Key.Category,
                g.Key.Currency,
                Count = g.Count(),
                TotalSaving = g.Sum(r => r.EstimatedMonthlySaving ?? 0m),
            })
            .ToListAsync(ct);

        // Collapse multi-currency groups per category (take the dominant currency)
        var result = groups
            .GroupBy(g => g.Category)
            .Select(g =>
            {
                var dominant = g.OrderByDescending(x => x.Count).First();
                return new RecommendationCategorySummary
                {
                    Category = g.Key,
                    Count = g.Sum(x => x.Count),
                    TotalEstimatedMonthlySaving = g.Sum(x => x.TotalSaving),
                    Currency = dominant.Currency,
                };
            })
            .OrderBy(s => s.Category)
            .ToList();

        cache.Set<IReadOnlyList<RecommendationCategorySummary>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    public async Task<int> GetActiveCountAsync(
        RecommendationFilter filter, CancellationToken ct = default)
    {
        // Uncached, unlike the category summary: the badge has to drop the moment a user
        // dismisses or snoozes a finding, and this is a single indexed COUNT.
        // Force IncludeDismissed=false so dismissed and snoozed findings never reach the badge.
        var countFilter = filter with { IncludeDismissed = false };
        return await BuildQuery(countFilter).CountAsync(ct);
    }

    public async Task<bool> ApplyActionAsync(Guid id, RecommendationActionType action, int? snoozeDays, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default)
    {
        var rec = await db.Recommendations.FindAsync([id], ct);
        if (rec is null) return false;

        if (allowedTenancyIds is not null)
        {
            var allowed = await db.AzureSubscriptions
                .AnyAsync(s => s.SubscriptionId == rec.SubscriptionId && allowedTenancyIds.Contains(s.TenancyId), ct);
            if (!allowed) return false;
        }

        rec.ActionTaken = action;

        if (action == RecommendationActionType.Snoozed)
        {
            rec.SnoozedUntil = DateTime.UtcNow.AddDays(snoozeDays ?? 7);
        }
        else
        {
            rec.DismissedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<Recommendation>> GetAllForSubscriptionsAsync(
        IEnumerable<string> subscriptionIds, CancellationToken ct = default)
    {
        var ids = subscriptionIds.ToList();
        if (ids.Count == 0) return [];

        return await db.Recommendations
            .Where(r => ids.Contains(r.SubscriptionId))
            .ToListAsync(ct);
    }

    public async Task BulkInsertAsync(IEnumerable<Recommendation> recommendations, CancellationToken ct = default)
    {
        var batch = recommendations.ToList();
        if (batch.Count == 0) return;

        // Re-query the DB to remove any (ResourceArmId, Category) pairs that may have been
        // inserted by a concurrent evaluation run since the caller built its existingLookup.
        // The unique index on (ResourceArmId, Category) is the authoritative guard; this check
        // minimises noisy constraint-violation exceptions under normal concurrency.
        var incomingArmIds = batch.Select(r => r.ResourceArmId).Distinct().ToList();
        var alreadyPresent = await db.Recommendations
            .Where(r => incomingArmIds.Contains(r.ResourceArmId))
            .Select(r => new { r.ResourceArmId, r.Category })
            .ToListAsync(ct);

        if (alreadyPresent.Count > 0)
        {
            var presentKeys = alreadyPresent
                .Select(r => (r.ResourceArmId, r.Category))
                .ToHashSet();
            batch = batch.Where(r => !presentKeys.Contains((r.ResourceArmId, r.Category))).ToList();
        }

        if (batch.Count == 0) return;

        db.Recommendations.AddRange(batch);
        await db.SaveChangesAsync(ct);
    }

    public async Task BulkUpdateAsync(IEnumerable<Recommendation> recommendations, CancellationToken ct = default)
    {
        var batch = recommendations.ToList();
        if (batch.Count == 0) return;

        // Attach and update only the mutable fields tracked by EF Core change tracker
        foreach (var rec in batch)
            db.Recommendations.Update(rec);

        await db.SaveChangesAsync(ct);
    }

    public async Task AutoCancelStaleAsync(IEnumerable<Guid> ids, CancellationToken ct = default)
    {
        var idList = ids.ToList();
        if (idList.Count == 0) return;

        var now = DateTime.UtcNow;
        await db.Recommendations
            .Where(r => idList.Contains(r.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.DismissedAt, now)
                .SetProperty(r => r.ActionTaken, RecommendationActionType.AutoResolved),
            ct);
    }

    public async Task MarkImplementedForDeletedResourcesAsync(
        IEnumerable<string> deletedArmIds, CancellationToken ct = default)
    {
        var ids = deletedArmIds.ToList();
        if (ids.Count == 0) return;

        var now = DateTime.UtcNow;
        await db.Recommendations
            .Where(r => ids.Contains(r.ResourceArmId) && r.DismissedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(r => r.DismissedAt, now)
                .SetProperty(r => r.ActionTaken, RecommendationActionType.Implemented),
            ct);
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    private static string BuildCacheKey(string method, RecommendationFilter filter)
    {
        var allowed = filter.AllowedTenancyIds is null ? "*"
            : string.Join(",", filter.AllowedTenancyIds.Select(id => id.ToString()).OrderBy(s => s));
        var since = filter.DetectedSince?.ToString("O") ?? "*";
        return $"cirrova:{method}:{filter.TenancyId}:{filter.SubscriptionId ?? "*"}:{allowed}:{since}";
    }

    private static IQueryable<Recommendation> ApplySort(IQueryable<Recommendation> query, string? sortBy, bool descending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "resourcename" => descending
                ? query.OrderByDescending(r => r.ResourceName).ThenByDescending(r => r.EstimatedMonthlySaving)
                : query.OrderBy(r => r.ResourceName).ThenByDescending(r => r.EstimatedMonthlySaving),
            // Severity is stored as a string; use an explicit key to ensure High < Medium < Low ordering.
            "severity" => descending
                ? query.OrderByDescending(r => r.Severity == RecommendationSeverity.High ? 0 : r.Severity == RecommendationSeverity.Medium ? 1 : 2).ThenByDescending(r => r.EstimatedMonthlySaving)
                : query.OrderBy(r => r.Severity == RecommendationSeverity.High ? 0 : r.Severity == RecommendationSeverity.Medium ? 1 : 2).ThenByDescending(r => r.EstimatedMonthlySaving),
            "category" => descending
                ? query.OrderByDescending(r => r.Category).ThenByDescending(r => r.EstimatedMonthlySaving)
                : query.OrderBy(r => r.Category).ThenByDescending(r => r.EstimatedMonthlySaving),
            _ => descending
                ? query.OrderByDescending(r => r.EstimatedMonthlySaving).ThenBy(r => r.ResourceName)
                : query.OrderBy(r => r.EstimatedMonthlySaving).ThenBy(r => r.ResourceName),
        };
    }

    private IQueryable<Recommendation> BuildQuery(RecommendationFilter filter)
    {
        // If caller has access to no tenancies, return nothing without hitting the DB.
        if (filter.AllowedTenancyIds is not null && filter.AllowedTenancyIds.Count == 0)
            return db.Recommendations.Where(_ => false);

        IQueryable<Recommendation> query = db.Recommendations;

        if (!filter.IncludeDismissed)
        {
            var now = DateTime.UtcNow;
            query = query.Where(r => r.DismissedAt == null
                                  && (r.SnoozedUntil == null || r.SnoozedUntil <= now));
        }

        if (filter.Category.HasValue)
            query = query.Where(r => r.Category == filter.Category.Value);

        if (filter.Severity.HasValue)
            query = query.Where(r => r.Severity == filter.Severity.Value);

        if (!string.IsNullOrWhiteSpace(filter.SubscriptionId))
            query = query.Where(r => r.SubscriptionId == filter.SubscriptionId);

        if (filter.TenancyId.HasValue)
        {
            var subIds = db.AzureSubscriptions
                .Where(s => s.TenancyId == filter.TenancyId.Value)
                .Select(s => s.SubscriptionId);
            query = query.Where(r => subIds.Contains(r.SubscriptionId));
        }

        if (filter.AllowedTenancyIds is not null)
        {
            var allowedSubIds = db.AzureSubscriptions
                .Where(s => filter.AllowedTenancyIds.Contains(s.TenancyId))
                .Select(s => s.SubscriptionId);
            query = query.Where(r => allowedSubIds.Contains(r.SubscriptionId));
        }

        if (!string.IsNullOrWhiteSpace(filter.ResourceArmId))
            query = query.Where(r => r.ResourceArmId == filter.ResourceArmId);

        if (filter.DetectedSince.HasValue)
            query = query.Where(r => r.DetectedAt >= filter.DetectedSince.Value);

        return query;
    }
}
