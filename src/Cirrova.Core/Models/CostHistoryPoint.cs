namespace Cirrova.Core.Models;

public record CostHistoryPoint
{
    public DateOnly Date { get; init; }
    public decimal Cost { get; init; }
    public string Currency { get; init; } = string.Empty;
}
