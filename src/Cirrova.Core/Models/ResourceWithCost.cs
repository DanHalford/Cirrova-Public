using Cirrova.Core.Models.Resources;

namespace Cirrova.Core.Models;

/// <summary>
/// Pairs an <see cref="AzureResourceBase"/> with its cost summary from
/// <c>vw_ResourceCostSummary</c>.  Cost fields are null when no billing data
/// has been collected for the resource yet. <see cref="Tags"/> holds the resource's
/// displayable tags (Azure-internal hidden tags excluded), empty when it has none.
/// </summary>
public record ResourceWithCost(
    AzureResourceBase                   Resource,
    decimal?                            AvgDailyCost,
    decimal?                            EstimatedMonthlyCost,
    decimal?                            Last30DayCost,
    string?                             Currency,
    IReadOnlyDictionary<string, string> Tags);
