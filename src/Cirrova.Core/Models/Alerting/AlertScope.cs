namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// Deserialized scope filter stored as JSON on an <see cref="AlertRule"/>.
/// Which fields are relevant depends on the rule's EventType:
/// AnomalyDetected/Resolved → TenancyIds, SubscriptionIds, ResourceGroupNames, TagFilters
/// BudgetBreached            → BudgetIds
/// SnapshotFailed            → TenancyIds
/// Empty/null arrays mean "match all" for that dimension.
/// </summary>
public record AlertScope
{
    public Guid[]? TenancyIds { get; init; }
    public string[]? SubscriptionIds { get; init; }
    public string[]? ResourceGroupNames { get; init; }
    public Dictionary<string, string>? TagFilters { get; init; }
    public Guid[]? BudgetIds { get; init; }
}
