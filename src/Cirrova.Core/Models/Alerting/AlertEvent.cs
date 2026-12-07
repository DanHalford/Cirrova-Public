using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// An event raised by the platform that may trigger one or more alert rules.
/// </summary>
public record AlertEvent
{
    public required Guid OrganisationId { get; init; }
    public required AlertEventType EventType { get; init; }

    /// <summary>
    /// String ID of the entity that raised this event
    /// (anomaly ID, budget ID, snapshot run ID).
    /// </summary>
    public required string EntityId { get; init; }

    /// <summary>
    /// Secondary state key for deduplication. For budget events this is the
    /// crossed threshold percentage; for anomaly events it is "detected" or "resolved";
    /// for snapshot events it is "failed".
    /// </summary>
    public required string EntityStateKey { get; init; }

    // ── Scope context for rule matching ─────────────────────────────────────

    /// <summary>Tenancy that generated this event. Used for anomaly and snapshot rules.</summary>
    public Guid? TenancyId { get; init; }

    /// <summary>ARM subscription ID. Used for anomaly rule matching.</summary>
    public string? SubscriptionId { get; init; }

    /// <summary>Resource group name. Used for anomaly rule matching.</summary>
    public string? ResourceGroupName { get; init; }

    /// <summary>Resource tags as key-value pairs. Used for tag-filter anomaly rules.</summary>
    public Dictionary<string, string>? Tags { get; init; }

    /// <summary>Budget ID. Used for budget rule matching.</summary>
    public Guid? BudgetId { get; init; }

    // ── Notification content ─────────────────────────────────────────────────

    /// <summary>Event-specific data serialised by the dispatcher into each channel's payload format.</summary>
    public required object Payload { get; init; }
}
