using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IRecommendationRepository
{
    /// <summary>Returns paginated recommendations matching the given filter.</summary>
    Task<(IReadOnlyList<Recommendation> Items, int Total)> GetFilteredAsync(
        RecommendationFilter filter, int skip, int take, CancellationToken ct = default);

    /// <summary>
    /// Returns a category-level summary: count of active (non-dismissed) recommendations
    /// and total estimated monthly saving per category.
    /// </summary>
    Task<IReadOnlyList<RecommendationCategorySummary>> GetCategorySummariesAsync(
        RecommendationFilter filter, CancellationToken ct = default);

    /// <summary>
    /// Returns the number of active recommendations — neither dismissed nor currently
    /// snoozed. Used for the nav badge.
    /// </summary>
    Task<int> GetActiveCountAsync(
        RecommendationFilter filter, CancellationToken ct = default);

    /// <summary>
    /// Applies a user action to the specified recommendation.
    /// Snooze hides the recommendation until the snooze period expires;
    /// all other actions dismiss it permanently.
    /// When <paramref name="allowedTenancyIds"/> is provided, the recommendation must belong to one of those tenancies.
    /// </summary>
    Task<bool> ApplyActionAsync(Guid id, RecommendationActionType action, int? snoozeDays, IReadOnlyList<Guid>? allowedTenancyIds = null, CancellationToken ct = default);

    /// <summary>
    /// Returns all recommendations (active, snoozed, and dismissed) for the given subscription IDs.
    /// Used by the evaluator to perform upsert logic instead of delete-and-reinsert.
    /// </summary>
    Task<IReadOnlyList<Recommendation>> GetAllForSubscriptionsAsync(
        IEnumerable<string> subscriptionIds, CancellationToken ct = default);

    /// <summary>Bulk-inserts a set of newly-evaluated recommendations.</summary>
    Task BulkInsertAsync(IEnumerable<Recommendation> recommendations, CancellationToken ct = default);

    /// <summary>Bulk-updates the mutable fields of existing recommendations in-place.</summary>
    Task BulkUpdateAsync(IEnumerable<Recommendation> recommendations, CancellationToken ct = default);

    /// <summary>
    /// Marks the given recommendations as auto-resolved because the underlying condition
    /// is no longer present. Sets DismissedAt and ActionTaken = AutoResolved.
    /// </summary>
    Task AutoCancelStaleAsync(IEnumerable<Guid> ids, CancellationToken ct = default);

    /// <summary>
    /// Marks all active (non-dismissed) recommendations for the given ARM resource IDs as
    /// <see cref="RecommendationActionType.Implemented"/>, because the underlying resources
    /// no longer exist in Azure — they have been deleted or removed.
    /// </summary>
    Task MarkImplementedForDeletedResourcesAsync(
        IEnumerable<string> deletedArmIds, CancellationToken ct = default);
}
