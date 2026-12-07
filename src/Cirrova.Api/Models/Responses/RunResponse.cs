namespace Cirrova.Api.Models.Responses;

public sealed class RunResponse
{
    public Guid Id { get; init; }
    public Guid? TenancyId { get; init; }
    public DateTime StartedAt { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string Status { get; init; } = string.Empty;
    public string TriggerSource { get; init; } = string.Empty;
    public string RunType { get; init; } = string.Empty;
    public int ResourcesCollected { get; init; }
    public int CostRowsCollected { get; init; }
    public int UtilisationRowsCollected { get; init; }
    public string? ErrorMessage { get; init; }
    public TimeSpan? Duration => CompletedAt.HasValue ? CompletedAt.Value - StartedAt : null;
    public IReadOnlyList<RunSubscriptionResponse> Subscriptions { get; init; } = [];
}

public sealed class RunSubscriptionResponse
{
    public string SubscriptionId { get; init; } = string.Empty;
    public string SubscriptionName { get; init; } = string.Empty;
    public int ResourcesCollected { get; init; }
    public int CostRowsCollected { get; init; }
    public int UtilisationRowsCollected { get; init; }
    public DateTime? CompletedAt { get; init; }
    public string? ErrorMessage { get; init; }
}
