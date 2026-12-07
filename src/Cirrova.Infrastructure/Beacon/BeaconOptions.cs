namespace Cirrova.Infrastructure.Beacon;

public sealed class BeaconOptions
{
    public const string SectionName = "Cirrova:Beacon";
    public string? AppUrl { get; init; }
    public string? WebhookSigningSecret { get; init; }
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AppUrl) &&
        !string.IsNullOrWhiteSpace(WebhookSigningSecret);
}
