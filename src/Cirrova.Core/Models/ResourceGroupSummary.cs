namespace Cirrova.Core.Models;

/// <summary>
/// Aggregate view of a resource group: resource count and total estimated monthly cost.
/// </summary>
public record ResourceGroupSummary(
    string ResourceGroup,
    string SubscriptionId,
    string SubscriptionName,
    int ResourceCount,
    decimal? TotalEstimatedMonthlyCost,
    decimal? TotalLast30DayCost,
    string? Currency
);
