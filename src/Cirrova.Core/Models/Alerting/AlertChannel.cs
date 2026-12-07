using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// A named delivery endpoint (email list, Teams webhook, Slack webhook, or custom webhook)
/// configured at the organisation level for use in alert rules.
/// </summary>
public class AlertChannel
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }

    /// <summary>User-visible name, e.g. "Finance team Slack" or "ServiceNow webhook".</summary>
    public string Name { get; set; } = string.Empty;

    public AlertChannelType Type { get; set; }
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// JSON-serialised config blob. Structure varies by <see cref="Type"/>:
    /// Email   → <c>{ "recipients": [{ "email": "...", "displayName": "..." }] }</c>
    /// Teams   → <c>{ "webhookUrl": "..." }</c>
    /// Slack   → <c>{ "webhookUrl": "..." }</c>
    /// Webhook → <c>{ "url": "...", "signingKey": "...", "customHeaders": { "k": "v" } }</c>
    /// </summary>
    public string? ConfigJson { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
