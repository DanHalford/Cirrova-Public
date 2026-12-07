namespace Cirrova.Core.Models;

public record CostBreakdownItem(string Label, string? Id, decimal Cost, string? Currency);

public record CostBreakdown(
    DateOnly From,
    DateOnly To,
    decimal TotalCost,
    string? Currency,
    IReadOnlyList<CostBreakdownItem> BySubscription,
    IReadOnlyList<CostBreakdownItem> ByResourceGroup,
    IReadOnlyList<CostBreakdownItem> ByResourceType,
    IReadOnlyList<CostBreakdownItem> ByResource
);

public record CostCentreSummary(
    string TagValue,
    int ResourceCount,
    decimal TotalCost,
    string? Currency
);
