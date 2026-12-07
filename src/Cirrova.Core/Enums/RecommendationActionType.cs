namespace Cirrova.Core.Enums;

public enum RecommendationActionType
{
    NotRelevant,
    AcceptedRisk,
    Implemented,
    FalsePositive,
    Snoozed,
    /// <summary>
    /// The condition that triggered this recommendation was automatically resolved
    /// (e.g. an orphaned resource was re-attached, or utilisation rose above the threshold).
    /// Set by the recommendation evaluator, not by the user.
    /// </summary>
    AutoResolved,
}
