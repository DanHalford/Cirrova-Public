namespace Cirrova.Core.Interfaces;

public interface IRecommendationEvaluator
{
    /// <summary>
    /// Evaluates all cost-reduction recommendations for the given subscriptions,
    /// replaces any existing non-dismissed recommendations for those subscriptions,
    /// and persists the results. Alerts are dispatched only for <paramref name="organisationId"/>
    /// when provided, matching the org that triggered the snapshot run.
    /// </summary>
    Task EvaluateAsync(IEnumerable<string> subscriptionIds, Guid? organisationId = null, CancellationToken ct = default);
}
