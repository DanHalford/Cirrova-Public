using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// An org-level alert rule that fires when a matching event occurs and
/// delivers notifications to one or more named <see cref="AlertChannel"/>s.
/// </summary>
public class AlertRule
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }

    /// <summary>User-visible name, e.g. "FinTech anomaly → Finance Slack".</summary>
    public string Name { get; set; } = string.Empty;

    public AlertEventType EventType { get; set; }
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// JSON-serialised <see cref="AlertScope"/> controlling which events match this rule.
    /// Null scope means "match all events of the configured type".
    /// </summary>
    public string? ScopeJson { get; set; }

    /// <summary>
    /// JSON-serialised ordered array of <see cref="AlertChannel"/> IDs to notify when the rule fires.
    /// </summary>
    public string? ChannelIdsJson { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
