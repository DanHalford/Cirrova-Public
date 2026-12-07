namespace Cirrova.Core.Models;

/// <summary>
/// Summary of resources grouped by ARM type, including count and aggregated monthly cost.
/// </summary>
public record ResourceTypeSummary(
    string ArmResourceType,
    string ResourceTypeFriendly,
    int Count,
    decimal TotalMonthlyCost,
    string? Currency
);
