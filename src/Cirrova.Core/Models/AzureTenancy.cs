using Cirrova.Core.Enums;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Models;

public class AzureTenancy
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string AzureTenantId { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
    public string? CostCentreTagPrefix { get; set; }

    /// <summary>
    /// The Azure tag key used to signal a resource's intended expiry date, e.g. <c>cirrova-expires</c>.
    /// Null means the expiry-tagging feature is disabled for this tenancy.
    /// </summary>
    public string? ExpiryTagName { get; set; }

    /// <summary>
    /// Minimum daily cost increase (in the tenancy's currency) required before an anomaly is raised.
    /// Null means the system default applies.
    /// </summary>
    public decimal? AnomalyMinDailyIncrease { get; set; }

    /// <summary>
    /// Minimum percentage increase (e.g. 0.10 = 10%) required before an anomaly is raised.
    /// Null means the system default applies.
    /// </summary>
    public decimal? AnomalyMinPercentageIncrease { get; set; }

    /// <summary>
    /// JSON array of email addresses to notify when a new High-severity anomaly is detected.
    /// Null or empty means no email alerts are sent.
    /// </summary>
    public string? AnomalyAlertRecipientsJson { get; set; }

    /// <summary>
    /// Microsoft Teams incoming webhook URL to post an Adaptive Card when a new High-severity
    /// anomaly is detected. Null means Teams notifications are disabled for this tenancy.
    /// </summary>
    public string? TeamsWebhookUrl { get; set; }

    /// <summary>
    /// Slack incoming webhook URL to post a Block Kit message when a new High-severity
    /// anomaly is detected. Null means Slack notifications are disabled for this tenancy.
    /// </summary>
    public string? SlackWebhookUrl { get; set; }

    /// <summary>Deserialised view of <see cref="AnomalyAlertRecipientsJson"/>.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> AnomalyAlertRecipients =>
        string.IsNullOrWhiteSpace(AnomalyAlertRecipientsJson)
            ? []
            : System.Text.Json.JsonSerializer.Deserialize<List<string>>(AnomalyAlertRecipientsJson) ?? [];

    public CredentialStatus CredentialStatus { get; set; } = CredentialStatus.Unknown;
    public DateTime? CredentialLastChecked { get; set; }
    public string? CredentialLastError { get; set; }
    /// <summary>When the credential-failure email was last sent, used to avoid re-alerting more than once per 24 hours.</summary>
    public DateTime? CredentialFailureNotifiedAt { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public Organisation Organisation { get; set; } = null!;
    public ICollection<TenancyCredential> Credentials { get; set; } = [];
    public ICollection<AzureSubscription> Subscriptions { get; set; } = [];
    public ICollection<SnapshotRun> SnapshotRuns { get; set; } = [];
    public ICollection<TenancyMembership> TenancyMemberships { get; set; } = [];
    public ICollection<TenancyWebhook> Webhooks { get; set; } = [];
}
