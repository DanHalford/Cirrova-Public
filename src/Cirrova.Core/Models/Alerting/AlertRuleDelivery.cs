using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// Records a delivery attempt for an alert rule × event instance × channel.
/// Used for deduplication (don't re-alert on the same event) and audit history.
/// </summary>
public class AlertRuleDelivery
{
    public Guid Id { get; set; }
    public Guid AlertRuleId { get; set; }
    public Guid AlertChannelId { get; set; }
    public AlertEventType EventType { get; set; }

    /// <summary>
    /// String identifier for the entity that triggered this delivery
    /// (anomaly ID, budget ID, snapshot run ID).
    /// </summary>
    public string EntityId { get; set; } = string.Empty;

    /// <summary>
    /// Secondary dedup key representing the entity's state at the time of delivery.
    /// For budget events this is the threshold percentage ("75"); for anomaly events
    /// it is "detected" or "resolved"; for snapshot events it is "failed".
    /// </summary>
    public string EntityStateKey { get; set; } = string.Empty;

    public AlertDeliveryStatus Status { get; set; }
    public DateTime AttemptedAt { get; set; }
    public string? ErrorMessage { get; set; }
}
