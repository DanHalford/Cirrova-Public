namespace Cirrova.Api.Models.Responses;

public sealed class ResourceResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ResourceGroup { get; init; } = string.Empty;
    public string SubscriptionName { get; init; } = string.Empty;
    public string ArmResourceType { get; init; } = string.Empty;
    public string ResourceTypeFriendly { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    /// <summary>Normalised ARM resource ID — use to query cost summary endpoint.</summary>
    public string ArmResourceId { get; init; } = string.Empty;
    /// <summary>Tags on the resource (Azure-internal hidden tags excluded). Empty when it has none.</summary>
    public IReadOnlyDictionary<string, string> Tags { get; init; } = new Dictionary<string, string>();
    public string? Properties { get; init; }
    /// <summary>Mean daily cost across all collected data. Null when no billing data exists yet.</summary>
    public decimal? AvgDailyCost { get; init; }
    /// <summary>Projected monthly cost (AvgDailyCost × 365.25 / 12). Null when no billing data exists yet.</summary>
    public decimal? EstimatedMonthlyCost { get; init; }
    /// <summary>Actual spend in the last 30 calendar days. Null when no billing data exists yet.</summary>
    public decimal? Last30DayCost { get; init; }
    public string? Currency { get; init; }
    /// <summary>Type-specific descriptive fields (e.g. VM size, SKU, pricing tier). Null for generic resources.</summary>
    public Dictionary<string, string>? TypeDetails { get; init; }
    /// <summary>Type-specific numeric performance metrics (e.g. CPU %, memory). Null when not applicable or not yet collected.</summary>
    public Dictionary<string, double>? TypeMetrics { get; init; }
    /// <summary>When the performance metrics snapshot was collected. Null when TypeMetrics is null.</summary>
    public DateTime? MetricsCollectedAt { get; init; }
    /// <summary>UTC timestamp when Cirrova first observed this resource.</summary>
    public DateTime FirstSeenAt { get; init; }
    /// <summary>Parsed expiry date from the tenancy's configured expiry tag. Null when the feature is disabled or the tag is absent.</summary>
    public DateTime? ExpiresAt { get; init; }
    /// <summary>True when the expiry tag key is present but its value could not be parsed as a date.</summary>
    public bool ExpiryTagInvalid { get; init; }
    /// <summary>UTC timestamp when this resource was soft-deleted. Null for currently active resources.</summary>
    public DateTime? DeletedAt { get; init; }
}
