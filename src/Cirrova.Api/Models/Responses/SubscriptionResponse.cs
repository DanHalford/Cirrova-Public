namespace Cirrova.Api.Models.Responses;

public sealed class SubscriptionResponse
{
    public string SubscriptionId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public Guid TenancyId { get; init; }
    public string TenancyName { get; init; } = string.Empty;
    public DateTime FirstSeenAt { get; init; }
    public DateTime LastSeenAt { get; init; }
}
