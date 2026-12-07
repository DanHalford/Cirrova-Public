using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

/// <summary>
/// A cost anomaly detected by comparing recent daily spend against a rolling baseline.
/// Anomalies are upserted (not deleted and re-created) so that temporal state such as
/// <see cref="DetectedAt"/> and <see cref="AcknowledgedAt"/> is preserved across runs.
/// </summary>
public class CostAnomaly
{
    public Guid Id { get; set; }

    /// <summary>Normalised ARM resource ID (lower-case, no trailing slash).</summary>
    public string ResourceArmId { get; set; } = string.Empty;

    public string ResourceName { get; set; } = string.Empty;
    public string ResourceType { get; set; } = string.Empty;
    public string ResourceGroup { get; set; } = string.Empty;
    public string SubscriptionId { get; set; } = string.Empty;
    public string SubscriptionName { get; set; } = string.Empty;

    public AnomalySeverity Severity { get; set; }
    public AnomalyStatus Status { get; set; }

    /// <summary>Average daily cost during the baseline window.</summary>
    public decimal BaselineDailyAverage { get; set; }

    /// <summary>Average daily cost during the recent (anomalous) window.</summary>
    public decimal AnomalyDailyAverage { get; set; }

    public string Currency { get; set; } = string.Empty;

    /// <summary>Human-readable explanation of the anomaly.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>The first calendar day in the recent window where cost exceeded the baseline.</summary>
    public DateOnly AnomalyStartDate { get; set; }

    /// <summary>UTC timestamp when this anomaly was first detected.</summary>
    public DateTime DetectedAt { get; set; }

    /// <summary>UTC timestamp when a user acknowledged this anomaly; null if not acknowledged.</summary>
    public DateTime? AcknowledgedAt { get; set; }

    /// <summary>UTC timestamp when the anomaly was auto-resolved (cost returned to normal); null if still active.</summary>
    public DateTime? ResolvedAt { get; set; }
}
