namespace Cirrova.Core.Models;

/// <summary>A single day's cost for one group (tenancy / subscription / resource group).</summary>
public record GroupedCostPoint
{
    public DateOnly Date { get; init; }
    public string GroupId { get; init; } = string.Empty;
    public string GroupName { get; init; } = string.Empty;
    public decimal Cost { get; init; }
    public string Currency { get; init; } = string.Empty;
}
