namespace Cirrova.Api.Models.Requests;

public sealed class UpdateOrganisationRequest
{
    /// <summary>New display name for the organisation.</summary>
    public string? Name { get; init; }

    /// <summary>ISO 4217 currency code for cost display (e.g. "USD", "GBP", "EUR").</summary>
    public string? DefaultCurrency { get; init; }
    public bool? EnforceMfa { get; init; }
}
