using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class RecommendationCategorySummary
{
    public RecommendationCategory Category { get; set; }
    public int Count { get; set; }
    public decimal TotalEstimatedMonthlySaving { get; set; }
    public string? Currency { get; set; }
}
