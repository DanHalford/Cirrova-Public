namespace Cirrova.Core.Models;

public class AzureSubscription
{
    public Guid Id { get; init; }
    public Guid TenancyId { get; init; }
    public AzureTenancy Tenancy { get; init; } = null!;
    public string SubscriptionId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsEnabled { get; init; } = true;
    public DateTime FirstSeenAt { get; init; }
    public DateTime LastSeenAt { get; init; }
}
