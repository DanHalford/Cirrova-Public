using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public record CostAnomalyFilter(
    AnomalySeverity? Severity = null,
    AnomalyStatus? Status = null,
    string? SubscriptionId = null,
    Guid? TenancyId = null,
    IReadOnlyList<Guid>? AllowedTenancyIds = null,
    /// <summary>Column to sort by. Accepted values: resourceName, severity, status, anomalyDailyAverage, increase, detectedAt. Defaults to severity.</summary>
    string? SortBy = null,
    bool SortDescending = false,
    string? ResourceArmId = null,
    /// <summary>When set, restricts results to anomalies first detected on or after this UTC timestamp.</summary>
    DateTime? DetectedSince = null);
