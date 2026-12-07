using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IBudgetRepository
{
    /// <summary>Returns paginated budgets with their current-period spend.</summary>
    Task<(IReadOnlyList<BudgetWithSpend> Items, int Total)> GetFilteredAsync(
        BudgetFilter filter, int skip, int take, CancellationToken ct = default);

    /// <summary>Returns a single budget with its current-period spend, or null.</summary>
    Task<BudgetWithSpend?> GetByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Returns all Subscription, ResourceGroup, and Tenancy scoped budgets for the given tenancy IDs.
    /// Used by the alert service after a collection run.
    /// </summary>
    Task<IReadOnlyList<Budget>> GetByTenancyIdsAsync(IReadOnlyList<Guid> tenancyIds, CancellationToken ct = default);

    /// <summary>Returns all TagCollection budgets for the given organisation. Used by the alert service.</summary>
    Task<IReadOnlyList<Budget>> GetTagCollectionBudgetsByOrganisationIdAsync(Guid organisationId, CancellationToken ct = default);

    /// <summary>
    /// Returns the total amount of all subscription-level budgets belonging to the given tenancy
    /// for the specified period. Used to enforce the tenancy-budget sanity check.
    /// </summary>
    Task<decimal> GetSubscriptionBudgetsTotalForTenancyAsync(Guid tenancyId, BudgetPeriod period, CancellationToken ct = default);

    Task<Budget> CreateAsync(Budget budget, CancellationToken ct = default);
    Task<bool> UpdateAsync(Budget budget, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);

    /// <summary>Updates alert deduplication state after an alert has been sent.</summary>
    Task UpdateAlertStateAsync(Guid id, int lastAlertedThreshold, DateOnly periodStart, CancellationToken ct = default);
}
