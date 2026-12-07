namespace Cirrova.Core.Models;

/// <summary>
/// Keyless read model projected from the <c>vw_ResourceCostSummary</c> database view.
/// Provides pre-computed cost aggregates for a resource across all collected daily cost data.
/// </summary>
public class ResourceCostSummary
{
    /// <summary>Normalised ARM resource ID — joins to <see cref="ResourceDailyCost.ResourceArmId"/>.</summary>
    public string ResourceArmId { get; set; } = string.Empty;

    /// <summary>Mean daily cost across all days of data in this run.</summary>
    public decimal AvgDailyCost { get; set; }

    /// <summary>AvgDailyCost × 365.25 / 12 — projected monthly run-rate.</summary>
    public decimal EstimatedMonthlyCost { get; set; }

    /// <summary>Billing currency reported by Azure Cost Management.</summary>
    public string Currency { get; set; } = string.Empty;

    /// <summary>Total cost recorded in the last 30 calendar days.</summary>
    public decimal Last30DayCost { get; set; }

    /// <summary>Number of daily data points used to compute the average.</summary>
    public int DaysOfData { get; set; }
}
