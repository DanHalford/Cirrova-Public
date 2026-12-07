namespace Cirrova.Api.Models.Responses;

public sealed class TenancyResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string AzureTenantId { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public string? CostCentreTagPrefix { get; init; }
    public string? ExpiryTagName { get; init; }
    public decimal? AnomalyMinDailyIncrease { get; init; }
    public decimal? AnomalyMinPercentageIncrease { get; init; }
    public IReadOnlyList<string> AnomalyAlertRecipients { get; init; } = [];
    public string? TeamsWebhookUrl { get; init; }
    public string? SlackWebhookUrl { get; init; }
    public string CredentialStatus { get; init; } = "Unknown";
    public DateTime? CredentialLastChecked { get; init; }
    public string? CredentialLastError { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public IReadOnlyList<string> SubscriptionIds { get; init; } = [];
    public IReadOnlyList<CredentialSummaryResponse> Credentials { get; init; } = [];
}

public sealed class CredentialSummaryResponse
{
    public Guid Id { get; init; }
    public string CredentialType { get; init; } = string.Empty;
    public string? ClientId { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
}
