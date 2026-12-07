namespace Cirrova.Core.Collection;

public sealed class ResourceEnrichmentContext
{
    public string SubscriptionId { get; init; } = string.Empty;
    public string SubscriptionName { get; init; } = string.Empty;
    public string ResourceGroupName { get; init; } = string.Empty;
    public string ResourceGroupId { get; init; } = string.Empty;
    public string ResourceName { get; init; } = string.Empty;
    public string ArmResourceType { get; init; } = string.Empty;
    public string ResourceTypeFriendly { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    /// <summary>Normalised (lower-case, trailing-slash-trimmed) ARM resource ID.</summary>
    public string ArmResourceId { get; init; } = string.Empty;
    /// <summary>Tags read from ARM, or null when the resource was not returned by ARM.</summary>
    public IReadOnlyDictionary<string, string>? Tags { get; init; }

    /// <summary>
    /// Optional Azure Monitor metrics client for fetching resource performance data.
    /// Typed as <c>object?</c> to avoid a direct Azure SDK dependency in Core; cast to
    /// <c>MetricsQueryClient</c> in Infrastructure enrichers that need it.
    /// </summary>
    public object? MetricsClient { get; init; }

    /// <summary>
    /// How far back from now to query Azure Monitor metrics.
    /// Defaults to 24 hours for standard runs; 30 days for deep-history runs.
    /// </summary>
    public TimeSpan MetricsLookback { get; init; } = TimeSpan.FromHours(24);

    /// <summary>
    /// Bucket size for Azure Monitor metric queries.
    /// Both standard and deep-history runs use 1-hour granularity.
    /// </summary>
    public TimeSpan MetricsGranularity { get; init; } = TimeSpan.FromHours(1);
}
