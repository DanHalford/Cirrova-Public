using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class CostAnomalySummary
{
    public AnomalySeverity Severity { get; set; }
    public int Count { get; set; }

    /// <summary>
    /// Estimated monthly cost impact: sum of (AnomalyDailyAverage − BaselineDailyAverage) × 30
    /// across all active anomalies in this severity group.
    /// </summary>
    public decimal TotalEstimatedMonthlyImpact { get; set; }

    public string? Currency { get; set; }
}
