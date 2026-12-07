using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public record RecommendationFilter(
    RecommendationCategory? Category = null,
    RecommendationSeverity? Severity = null,
    string? SubscriptionId = null,
    Guid? TenancyId = null,
    bool IncludeDismissed = false,
    /// <summary>
    /// When set (non-null), restricts results to recommendations belonging to tenancies in this list.
    /// An empty list means the caller has access to no tenancies and the result will always be empty.
    /// A null value means no tenancy restriction (org owners).
    /// </summary>
    IReadOnlyList<Guid>? AllowedTenancyIds = null,
    /// <summary>Column to sort by. Accepted values: resourceName, severity, category, estimatedMonthlySaving. Defaults to estimatedMonthlySaving.</summary>
    string? SortBy = null,
    bool SortDescending = true,
    string? ResourceArmId = null,
    /// <summary>When set, restricts results to anomalies first detected on or after this UTC timestamp.</summary>
    DateTime? DetectedSince = null);
