using Cirrova.Core.Enums;

namespace Cirrova.Api.Models.Requests;

public sealed class UpdateTenancyRequest
{
    // ── Tenancy fields ────────────────────────────────────────────────────────
    public string? Name { get; init; }
    public bool? IsEnabled { get; init; }
    public string? CostCentreTagPrefix { get; init; }
    public bool ClearCostCentreTagPrefix { get; init; }
    public string? ExpiryTagName { get; init; }
    public bool ClearExpiryTagName { get; init; }

    // ── Anomaly sensitivity ───────────────────────────────────────────────────
    // Null = leave unchanged; setting via the API always uses nullable so the
    // caller can clear a value by passing 0 or set it explicitly.
    public decimal? AnomalyMinDailyIncrease { get; init; }
    public bool ClearAnomalyMinDailyIncrease { get; init; }
    public decimal? AnomalyMinPercentageIncrease { get; init; }
    public bool ClearAnomalyMinPercentageIncrease { get; init; }

    // ── Anomaly alert recipients ──────────────────────────────────────────────
    // When set, replaces the entire recipients list. ClearAnomalyAlertRecipients
    // removes all recipients without requiring an explicit empty array.
    public List<string>? AnomalyAlertRecipients { get; init; }
    public bool ClearAnomalyAlertRecipients { get; init; }

    // ── Teams webhook ─────────────────────────────────────────────────────────
    public string? TeamsWebhookUrl { get; init; }
    public bool ClearTeamsWebhookUrl { get; init; }

    // ── Slack webhook ──────────────────────────────────────────────────────────
    public string? SlackWebhookUrl { get; init; }
    public bool ClearSlackWebhookUrl { get; init; }

    // ── Credential replacement ────────────────────────────────────────────────
    // When CredentialType is provided the active credential is replaced.
    // All existing credentials for the tenancy are retired and a single new
    // active credential is created from the fields below.
    public CredentialType? CredentialType { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? CertificateThumbprint { get; init; }
}
