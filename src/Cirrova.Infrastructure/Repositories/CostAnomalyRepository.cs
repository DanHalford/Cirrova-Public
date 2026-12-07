using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Cirrova.Infrastructure.Repositories;

public class CostAnomalyRepository(CirrovaDbContext db, IMemoryCache cache) : ICostAnomalyRepository
{
    public async Task<(IReadOnlyList<CostAnomaly> Items, int Total)> GetFilteredAsync(
        CostAnomalyFilter filter, int skip, int take, CancellationToken ct = default)
    {
        var query = BuildQuery(filter);

        var total = await query.CountAsync(ct);
        var items = await ApplySort(query, filter.SortBy, filter.SortDescending)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<IReadOnlyList<CostAnomalySummary>> GetSeveritySummariesAsync(
        CostAnomalyFilter filter, CancellationToken ct = default)
    {
        var cacheKey = BuildCacheKey("anomaly-severity-summary", filter);
        if (cache.TryGetValue(cacheKey, out IReadOnlyList<CostAnomalySummary>? cached))
            return cached!;

        // Summaries only include active (non-resolved) anomalies
        var summaryFilter = filter with { Status = null };
        var query = BuildQuery(summaryFilter)
            .Where(a => a.Status != AnomalyStatus.Resolved);

        var groups = await query
            .GroupBy(a => new { a.Severity, a.Currency })
            .Select(g => new
            {
                g.Key.Severity,
                g.Key.Currency,
                Count = g.Count(),
                TotalImpact = g.Sum(a => (a.AnomalyDailyAverage - a.BaselineDailyAverage) * 30m),
            })
            .ToListAsync(ct);

        var result = groups
            .GroupBy(g => g.Severity)
            .Select(g =>
            {
                var dominant = g.OrderByDescending(x => x.Count).First();
                return new CostAnomalySummary
                {
                    Severity = g.Key,
                    Count = g.Sum(x => x.Count),
                    TotalEstimatedMonthlyImpact = g.Sum(x => x.TotalImpact),
                    Currency = dominant.Currency,
                };
            })
            .OrderBy(s => s.Severity)
            .ToList();

        cache.Set<IReadOnlyList<CostAnomalySummary>>(cacheKey, result, TimeSpan.FromMinutes(5));
        return result;
    }

    public async Task<int> GetUnacknowledgedCountAsync(
        CostAnomalyFilter filter, CancellationToken ct = default)
    {
        // Uncached, unlike the severity summary: the badge has to drop the moment a user
        // acknowledges an anomaly, and this is a single indexed COUNT.
        // Acknowledging is the user saying "seen it", so only Active counts towards the badge.
        var countFilter = filter with { Status = null };
        return await BuildQuery(countFilter)
            .CountAsync(a => a.Status == AnomalyStatus.Active, ct);
    }

    public async Task<bool> AcknowledgeAsync(Guid id, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default)
    {
        var anomaly = await db.CostAnomalies.FindAsync([id], ct);
        if (anomaly is null) return false;

        if (allowedTenancyIds is not null)
        {
            var allowed = await db.AzureSubscriptions
                .AnyAsync(s => s.SubscriptionId == anomaly.SubscriptionId && allowedTenancyIds.Contains(s.TenancyId), ct);
            if (!allowed) return false;
        }

        anomaly.Status = AnomalyStatus.Acknowledged;
        anomaly.AcknowledgedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<CostAnomaly>> GetRecentForSubscriptionsAsync(
        IEnumerable<string> subscriptionIds, DateTime since, CancellationToken ct = default)
    {
        var ids = subscriptionIds.ToList();
        if (ids.Count == 0) return [];

        return await db.CostAnomalies
            .Where(a => ids.Contains(a.SubscriptionId) &&
                (a.Status != AnomalyStatus.Resolved || a.ResolvedAt >= since))
            .ToListAsync(ct);
    }

    public async Task UpsertAsync(IEnumerable<CostAnomaly> anomalies, CancellationToken ct = default)
    {
        var batch = anomalies.ToList();
        if (batch.Count == 0) return;

        foreach (var anomaly in batch)
        {
            var entry = db.Entry(anomaly);
            if (entry.State == EntityState.Detached)
            {
                var tracked = db.CostAnomalies.Local.FirstOrDefault(a => a.Id == anomaly.Id);

                if (tracked is not null || (anomaly.Id != Guid.Empty &&
                    await db.CostAnomalies.AnyAsync(a => a.Id == anomaly.Id, ct)))
                {
                    if (tracked is not null)
                        db.Entry(tracked).CurrentValues.SetValues(anomaly);
                    else
                        db.CostAnomalies.Update(anomaly);
                }
                else
                {
                    db.CostAnomalies.Add(anomaly);
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task ResolveAsync(IEnumerable<Guid> anomalyIds, CancellationToken ct = default)
    {
        var ids = anomalyIds.ToList();
        if (ids.Count == 0) return;

        var now = DateTime.UtcNow;
        await db.CostAnomalies
            .Where(a => ids.Contains(a.Id))
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.Status, AnomalyStatus.Resolved)
                .SetProperty(a => a.ResolvedAt, now),
            ct);
    }

    public async Task<bool> ResolveAsync(
        Guid anomalyId, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default)
    {
        var anomaly = await db.CostAnomalies.FindAsync([anomalyId], ct);
        if (anomaly is null) return false;

        if (allowedTenancyIds is not null)
        {
            var allowed = await db.AzureSubscriptions
                .AnyAsync(s => s.SubscriptionId == anomaly.SubscriptionId && allowedTenancyIds.Contains(s.TenancyId), ct);
            if (!allowed) return false;
        }

        anomaly.Status     = AnomalyStatus.Resolved;
        anomaly.ResolvedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<int> PurgeOlderThanAsync(Guid organisationId, DateOnly cutoff, CancellationToken ct = default)
    {
        var orgTenancyIds = db.AzureTenancies
            .Where(t => t.OrganisationId == organisationId)
            .Select(t => t.Id);

        var orgSubscriptionIds = db.AzureSubscriptions
            .Where(s => orgTenancyIds.Contains(s.TenancyId))
            .Select(s => s.SubscriptionId);

        return await db.CostAnomalies
            .Where(a => a.AnomalyStartDate < cutoff && orgSubscriptionIds.Contains(a.SubscriptionId))
            .ExecuteDeleteAsync(ct);
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    private static string BuildCacheKey(string method, CostAnomalyFilter filter)
    {
        var allowed = filter.AllowedTenancyIds is null ? "*"
            : string.Join(",", filter.AllowedTenancyIds.Select(id => id.ToString()).OrderBy(s => s));
        return $"cirrova:{method}:{filter.TenancyId}:{filter.SubscriptionId ?? "*"}:{allowed}";
    }

    // Severity is stored as a string, so we use an explicit integer key to ensure High < Medium < Low ordering.
    private static int SeverityOrder(AnomalySeverity s) =>
        s == AnomalySeverity.High ? 0 : s == AnomalySeverity.Medium ? 1 : 2;

    private static IQueryable<CostAnomaly> ApplySort(IQueryable<CostAnomaly> query, string? sortBy, bool descending)
    {
        return sortBy?.ToLowerInvariant() switch
        {
            "resourcename" => descending
                ? query.OrderByDescending(a => a.ResourceName).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2)
                : query.OrderBy(a => a.ResourceName).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2),
            "status" => descending
                ? query.OrderByDescending(a => a.Status).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2)
                : query.OrderBy(a => a.Status).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2),
            "anomalydailyaverage" => descending
                ? query.OrderByDescending(a => a.AnomalyDailyAverage).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2)
                : query.OrderBy(a => a.AnomalyDailyAverage).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2),
            "increase" => descending
                ? query.OrderByDescending(a => a.AnomalyDailyAverage - a.BaselineDailyAverage).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2)
                : query.OrderBy(a => a.AnomalyDailyAverage - a.BaselineDailyAverage).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2),
            "detectedat" => descending
                ? query.OrderByDescending(a => a.DetectedAt).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2)
                : query.OrderBy(a => a.DetectedAt).ThenBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2),
            // default: severity ascending (High first), then biggest increase
            _ => descending
                ? query.OrderByDescending(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2).ThenByDescending(a => a.AnomalyDailyAverage - a.BaselineDailyAverage)
                : query.OrderBy(a => a.Severity == AnomalySeverity.High ? 0 : a.Severity == AnomalySeverity.Medium ? 1 : 2).ThenByDescending(a => a.AnomalyDailyAverage - a.BaselineDailyAverage),
        };
    }

    private IQueryable<CostAnomaly> BuildQuery(CostAnomalyFilter filter)
    {
        if (filter.AllowedTenancyIds is not null && filter.AllowedTenancyIds.Count == 0)
            return db.CostAnomalies.Where(_ => false);

        IQueryable<CostAnomaly> query = db.CostAnomalies;

        if (filter.Severity.HasValue)
            query = query.Where(a => a.Severity == filter.Severity.Value);

        if (filter.Status.HasValue)
            query = query.Where(a => a.Status == filter.Status.Value);

        if (!string.IsNullOrWhiteSpace(filter.SubscriptionId))
            query = query.Where(a => a.SubscriptionId == filter.SubscriptionId);

        if (filter.TenancyId.HasValue)
        {
            var subIds = db.AzureSubscriptions
                .Where(s => s.TenancyId == filter.TenancyId.Value)
                .Select(s => s.SubscriptionId);
            query = query.Where(a => subIds.Contains(a.SubscriptionId));
        }

        if (filter.AllowedTenancyIds is not null)
        {
            var allowedSubIds = db.AzureSubscriptions
                .Where(s => filter.AllowedTenancyIds.Contains(s.TenancyId))
                .Select(s => s.SubscriptionId);
            query = query.Where(a => allowedSubIds.Contains(a.SubscriptionId));
        }

        if (!string.IsNullOrWhiteSpace(filter.ResourceArmId))
            query = query.Where(a => a.ResourceArmId == filter.ResourceArmId);

        if (filter.DetectedSince.HasValue)
            query = query.Where(a => a.DetectedAt >= filter.DetectedSince.Value);

        return query;
    }
}
