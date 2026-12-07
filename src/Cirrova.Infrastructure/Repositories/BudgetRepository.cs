using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class BudgetRepository(CirrovaDbContext db) : IBudgetRepository
{
    public async Task<(IReadOnlyList<BudgetWithSpend> Items, int Total)> GetFilteredAsync(
        BudgetFilter filter, int skip, int take, CancellationToken ct = default)
    {
        var query = BuildQuery(filter);

        var total = await query.CountAsync(ct);
        var budgets = await query
            .OrderBy(b => b.TenancyName)
            .ThenBy(b => b.Name)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);

        var result = new List<BudgetWithSpend>(budgets.Count);
        foreach (var budget in budgets)
            result.Add(await BuildBudgetWithSpendAsync(budget, ct));

        return (result, total);
    }

    public async Task<BudgetWithSpend?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var budget = await db.Budgets.FindAsync([id], ct);
        if (budget is null) return null;
        return await BuildBudgetWithSpendAsync(budget, ct);
    }

    public async Task<Budget> CreateAsync(Budget budget, CancellationToken ct = default)
    {
        budget.CreatedAt = DateTime.UtcNow;
        db.Budgets.Add(budget);
        await db.SaveChangesAsync(ct);
        return budget;
    }

    public async Task<IReadOnlyList<Budget>> GetByTenancyIdsAsync(
        IReadOnlyList<Guid> tenancyIds, CancellationToken ct = default)
    {
        if (tenancyIds.Count == 0) return [];
        return await db.Budgets
            .Where(b => b.TenancyId.HasValue && tenancyIds.Contains(b.TenancyId.Value))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Budget>> GetTagCollectionBudgetsByOrganisationIdAsync(
        Guid organisationId, CancellationToken ct = default)
    {
        return await db.Budgets
            .Where(b => b.Scope == BudgetScope.TagCollection && b.OrganisationId == organisationId)
            .ToListAsync(ct);
    }

    public async Task<decimal> GetSubscriptionBudgetsTotalForTenancyAsync(
        Guid tenancyId, BudgetPeriod period, CancellationToken ct = default)
    {
        return await db.Budgets
            .Where(b => b.Scope == BudgetScope.Subscription
                     && b.Period == period
                     && b.TenancyId == tenancyId)
            .SumAsync(b => b.Amount, ct);
    }

    public async Task<bool> UpdateAsync(Budget budget, CancellationToken ct = default)
    {
        var existing = await db.Budgets.FindAsync([budget.Id], ct);
        if (existing is null) return false;

        existing.Name = budget.Name;
        existing.Amount = budget.Amount;
        existing.Period = budget.Period;
        existing.AlertThresholdsJson = budget.AlertThresholdsJson;
        existing.AlertRecipientUserIdsJson = budget.AlertRecipientUserIdsJson;
        existing.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task UpdateAlertStateAsync(
        Guid id, int lastAlertedThreshold, DateOnly periodStart, CancellationToken ct = default)
    {
        var budget = await db.Budgets.FindAsync([id], ct);
        if (budget is null) return;

        budget.LastAlertedThreshold = lastAlertedThreshold;
        budget.LastAlertedPeriodStart = periodStart;
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var budget = await db.Budgets.FindAsync([id], ct);
        if (budget is null) return false;

        db.Budgets.Remove(budget);
        await db.SaveChangesAsync(ct);
        return true;
    }

    // -----------------------------------------------------------------------
    // Helpers
    // -----------------------------------------------------------------------

    private IQueryable<Budget> BuildQuery(BudgetFilter filter)
    {
        // Fast-path: user has no allowed tenancies and no org context — return nothing
        if (filter.AllowedTenancyIds is not null && filter.AllowedTenancyIds.Count == 0
            && filter.OrganisationId is null)
            return db.Budgets.Where(_ => false);

        IQueryable<Budget> query = db.Budgets;

        if (filter.Scope.HasValue)
            query = query.Where(b => b.Scope == filter.Scope.Value);

        if (filter.Period.HasValue)
            query = query.Where(b => b.Period == filter.Period.Value);

        if (filter.TenancyId.HasValue)
            query = query.Where(b => b.TenancyId == filter.TenancyId.Value);

        if (filter.AllowedTenancyIds is not null)
        {
            var orgId = filter.OrganisationId;
            query = query.Where(b =>
                (b.TenancyId.HasValue && filter.AllowedTenancyIds.Contains(b.TenancyId.Value)) ||
                (b.Scope == BudgetScope.TagCollection && orgId != null && b.OrganisationId == orgId));
        }

        return query;
    }

    private async Task<BudgetWithSpend> BuildBudgetWithSpendAsync(Budget budget, CancellationToken ct)
    {
        var (periodStart, periodEnd) = GetCurrentPeriodBounds(budget.Period);
        var spend = await CalculateSpendAsync(budget, periodStart, periodEnd, ct);

        return new BudgetWithSpend
        {
            Budget = budget,
            CurrentSpend = spend,
            PeriodStart = periodStart,
            PeriodEnd = periodEnd,
        };
    }

    private async Task<decimal> CalculateSpendAsync(
        Budget budget, DateOnly periodStart, DateOnly periodEnd, CancellationToken ct)
    {
        IQueryable<ResourceDailyCost> costQuery = db.ResourceDailyCosts
            .Where(c => c.Date >= periodStart && c.Date <= periodEnd);

        switch (budget.Scope)
        {
            case BudgetScope.Tenancy when budget.TenancyId.HasValue:
            {
                var armIds = db.AzureSubscriptions
                    .Where(s => s.TenancyId == budget.TenancyId.Value)
                    .Join(db.AllResources, s => s.SubscriptionId, r => r.SubscriptionId, (_, r) => r.ArmResourceId);
                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.Subscription:
            {
                var subIds = DeserializeTargets(budget.SubscriptionTargetsJson)
                    .Select(t => t.Id).ToList();
                if (subIds.Count == 0) return 0m;

                var armIds = db.AllResources
                    .Where(r => subIds.Contains(r.SubscriptionId))
                    .Select(r => r.ArmResourceId);
                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.ResourceGroup:
            {
                var rgTargets = DeserializeRgTargets(budget.ResourceGroupTargetsJson);
                if (rgTargets.Count == 0) return 0m;

                // Build the ARM ID set in-DB using a per-target union approach
                IQueryable<string>? armIds = null;
                foreach (var rg in rgTargets)
                {
                    var subId = rg.SubscriptionId;
                    var rgName = rg.Name;
                    var segment = db.AllResources
                        .Where(r => r.SubscriptionId == subId && r.ResourceGroup == rgName)
                        .Select(r => r.ArmResourceId);

                    armIds = armIds is null ? segment : armIds.Union(segment);
                }

                costQuery = costQuery.Where(c => armIds!.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.TagCollection when !string.IsNullOrWhiteSpace(budget.TagKey):
            {
                var tagKey = budget.TagKey.Trim();
                var tagValue = string.IsNullOrWhiteSpace(budget.TagValue) ? null : budget.TagValue.Trim();
                // Key and value comparisons are case-insensitive (column collation).
                var armIds = db.ResourceTags
                    .Where(t => t.Key == tagKey && (tagValue == null || t.Value == tagValue) &&
                                db.AllResources.Any(r => r.ArmResourceId == t.ArmResourceId))
                    .Select(t => t.ArmResourceId);

                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            default:
                return 0m;
        }

        return await costQuery.SumAsync(c => c.Cost, ct);
    }

    private static (DateOnly Start, DateOnly End) GetCurrentPeriodBounds(BudgetPeriod period)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return period switch
        {
            BudgetPeriod.Monthly => (
                new DateOnly(today.Year, today.Month, 1),
                new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),

            BudgetPeriod.Quarterly =>
                GetQuarterBounds(today),

            BudgetPeriod.Annual => (
                new DateOnly(today.Year, 1, 1),
                new DateOnly(today.Year, 12, 31)),

            _ => (new DateOnly(today.Year, today.Month, 1),
                  new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),
        };
    }

    private static (DateOnly Start, DateOnly End) GetQuarterBounds(DateOnly today)
    {
        var quarterStartMonth = ((today.Month - 1) / 3) * 3 + 1;
        var start = new DateOnly(today.Year, quarterStartMonth, 1);
        var endMonth = quarterStartMonth + 2;
        var end = new DateOnly(today.Year, endMonth, DateTime.DaysInMonth(today.Year, endMonth));
        return (start, end);
    }

    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static IReadOnlyList<BudgetSubscriptionTarget> DeserializeTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return System.Text.Json.JsonSerializer.Deserialize<BudgetSubscriptionTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static IReadOnlyList<BudgetResourceGroupTarget> DeserializeRgTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return System.Text.Json.JsonSerializer.Deserialize<BudgetResourceGroupTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }
}
