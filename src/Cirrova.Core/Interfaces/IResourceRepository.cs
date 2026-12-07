using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Core.Interfaces;

public interface IResourceRepository
{
    /// <summary>
    /// Upserts a batch of resources keyed on <c>ArmResourceId</c>.
    /// New resources are inserted; existing ones have their mutable fields updated.
    /// The stable <c>Id</c> GUID is preserved on update and only generated on first insert.
    /// </summary>
    Task BulkUpsertAsync(IEnumerable<AzureResourceBase> resources, CancellationToken cancellationToken = default);

    /// <summary>
    /// Upserts per-day cost rows keyed on <c>(ResourceArmId, Date)</c>.
    /// Existing rows are updated only when the cost value has changed.
    /// </summary>
    Task BulkUpsertDailyCostsAsync(IEnumerable<ResourceDailyCost> costs, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AzureResourceBase>> GetAllAsync(int skip = 0, int take = 500, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a paged list of resources with their cost summary fields pre-joined.
    /// </summary>
    Task<IReadOnlyList<ResourceWithCost>> GetAllWithCostsAsync(int skip = 0, int take = 500, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a filtered, sorted, paged list of resources with cost summaries,
    /// plus the total count of matching resources (for pagination metadata).
    /// </summary>
    Task<(IReadOnlyList<ResourceWithCost> Items, int Total)> GetFilteredWithCostsAsync(
        ResourceFilter filter, int skip = 0, int take = 100, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns resource type summaries (ARM type, friendly name, count, total monthly cost) across all resources,
    /// optionally scoped to a tenancy. Ordered by total monthly cost descending.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<ResourceTypeSummary>> GetResourceTypeSummariesAsync(
        Guid? tenancyId = null, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns aggregate summaries per resource group, optionally scoped to a subscription and/or tenancy.
    /// Each summary includes resource count and total estimated monthly cost.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<ResourceGroupSummary>> GetResourceGroupSummariesAsync(
        string? subscriptionId = null, Guid? tenancyId = null, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up a single resource by its stable surrogate <see cref="AzureResourceBase.Id"/> GUID,
    /// together with its cost summary.  Returns <c>null</c> if no resource with that ID exists.
    /// </summary>
    Task<ResourceWithCost?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Looks up a single resource by its normalised ARM resource ID,
    /// together with its cost summary.  Returns <c>null</c> if not found.
    /// </summary>
    Task<ResourceWithCost?> GetByArmResourceIdAsync(string armResourceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns actual daily cost data points for a specific resource, ordered chronologically.
    /// </summary>
    Task<IReadOnlyList<CostHistoryPoint>> GetCostHistoryAsync(string armResourceId, int maxDays = 90, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total cost incurred in the last 30 days for each subscription,
    /// queried directly from <c>ResourceDailyCosts</c> (including deleted resources).
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<(string SubscriptionId, decimal Total, string Currency)>> GetLast30DayCostsBySubscriptionAsync(
        IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total cost incurred in the last 30 days per resource group,
    /// queried directly from <c>ResourceDailyCosts</c> (including deleted resources).
    /// Results are keyed by (SubscriptionId, ResourceGroup) since the same name can appear in multiple subscriptions.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<(string SubscriptionId, string ResourceGroup, decimal Total, string Currency)>> GetLast30DayCostsByResourceGroupAsync(
        string? subscriptionId = null, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns daily aggregated cost totals grouped by date, optionally scoped to a tenancy,
    /// subscription, and/or resource group.  Useful for per-diem trend charts.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<CostHistoryPoint>> GetGroupedDailyCostHistoryAsync(
        string? subscriptionId = null, string? resourceGroup = null, Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null, int maxDays = 60, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns daily cost data grouped by a secondary dimension (tenancy, subscription, or resource group)
    /// in addition to date. Used by the Cost Explorer grouped chart view.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<GroupedCostPoint>> GetGroupedCostHistoryAsync(
        string groupBy, string? subscriptionId = null, string? resourceGroup = null,
        Guid? tenancyId = null, IReadOnlyList<Guid>? allowedTenancyIds = null,
        int maxDays = 60, string? tagKey = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns per-day distinct resource counts derived from cost data, optionally scoped
    /// to a subscription, resource group, and/or tenancy. Useful for trend sparklines and
    /// rolling-delta displays on dashboard stat cards.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyList<(DateOnly Date, int Count)>> GetResourceCountHistoryAsync(
        string? subscriptionId = null, string? resourceGroup = null, Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null, int days = 8, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all distinct tag keys present across resources, optionally scoped to a tenancy.
    /// Each key is paired with the distinct values used for that key across all resources.
    /// Tags are stored as serialised JSON dictionaries; this method deserialises them in-memory.
    /// When <paramref name="allowedTenancyIds"/> is non-null, results are restricted to those tenancies.
    /// </summary>
    Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> GetDistinctTagsAsync(
        Guid? tenancyId = null, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a mapping of ARM resource ID → stable DB GUID for each of the supplied ARM IDs
    /// that exists in the database. ARM IDs not found are simply absent from the result.
    /// </summary>
    Task<IReadOnlyDictionary<string, Guid>> GetIdsByArmIdsAsync(
        IEnumerable<string> armIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the visible tags (Azure-internal <c>hidden-link:</c> tags excluded) for each of the
    /// supplied ARM IDs, keyed case-insensitively by ARM ID. Tag dictionaries are case-insensitive
    /// on key. Resources with no tags are absent from the result.
    /// </summary>
    Task<IReadOnlyDictionary<string, Dictionary<string, string>>> GetTagsByArmIdsAsync(
        IEnumerable<string> armIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks resources in the given subscription as deleted if their ARM resource ID is not
    /// present in <paramref name="activeArmIds"/> (i.e. they were not seen in the latest
    /// Azure snapshot). Returns the ARM IDs of resources that were newly marked deleted.
    /// </summary>
    Task<IReadOnlyList<string>> MarkDeletedAsync(
        string subscriptionId, IEnumerable<string> activeArmIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns true if at least one resource exists for any of the given Azure subscription IDs.
    /// Used to detect a tenancy's first-ever collection run (no resources yet = first time).
    /// </summary>
    Task<bool> AnyExistForSubscriptionsAsync(IReadOnlyList<string> subscriptionIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns a cost breakdown for a specific date range grouped by subscription, resource group,
    /// and resource type. Optionally filtered to resources matching a specific tag key/value.
    /// </summary>
    Task<CostBreakdown> GetCostBreakdownAsync(
        DateOnly from, DateOnly to,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        string? subscriptionId = null,
        string? resourceGroup = null,
        string? tagKey = null,
        string? tagValue = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns cost totals grouped by the distinct values of <paramref name="tagKey"/> across
    /// all resources for the given date range. Used to power the Cost Centres dashboard.
    /// </summary>
    Task<IReadOnlyList<CostCentreSummary>> GetCostCentreBreakdownAsync(
        string tagKey,
        DateOnly from, DateOnly to,
        Guid? tenancyId = null,
        IReadOnlyList<Guid>? allowedTenancyIds = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Permanently deletes all <see cref="ResourceDailyCost"/> rows for the given organisation
    /// whose <see cref="ResourceDailyCost.Date"/> is earlier than <paramref name="cutoff"/>.
    /// Scoped to the organisation via its tenancies and subscriptions.
    /// Returns the number of rows deleted.
    /// </summary>
    Task<int> PurgeDailyCostsOlderThanAsync(Guid organisationId, DateOnly cutoff, CancellationToken cancellationToken = default);
}
