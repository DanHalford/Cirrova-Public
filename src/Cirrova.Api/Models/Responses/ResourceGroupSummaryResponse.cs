namespace Cirrova.Api.Models.Responses;

public sealed class ResourceGroupSummaryResponse
{
    public string ResourceGroup { get; init; } = string.Empty;
    public string SubscriptionId { get; init; } = string.Empty;
    public string SubscriptionName { get; init; } = string.Empty;
    public int ResourceCount { get; init; }
    public decimal? TotalEstimatedMonthlyCost { get; init; }
    public decimal? TotalLast30DayCost { get; init; }
    public string? Currency { get; init; }
}
