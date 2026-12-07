namespace Cirrova.Api.Models.Responses;

public sealed class ResourceTypeSummaryResponse
{
    public string ArmResourceType { get; init; } = string.Empty;
    public string ResourceTypeFriendly { get; init; } = string.Empty;
    public int Count { get; init; }
    public decimal TotalMonthlyCost { get; init; }
    public string? Currency { get; init; }
}
