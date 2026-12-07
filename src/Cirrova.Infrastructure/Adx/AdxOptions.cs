namespace Cirrova.Infrastructure.Adx;

public class AdxOptions
{
    public const string SectionName = "Cirrova:Adx";
    public required string ClusterUri { get; init; }
    public required string Database { get; init; }

    // Optional: when set, use client credentials auth (App Registration).
    // In dev, populate via user secrets. In production, leave unset and use Managed Identity.
    public string? TenantId { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }

    public bool HasClientCredentials =>
        !string.IsNullOrWhiteSpace(TenantId) &&
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret);
}
