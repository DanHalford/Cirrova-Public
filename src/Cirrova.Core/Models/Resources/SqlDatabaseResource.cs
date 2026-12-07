using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Core.Models.Resources;

public class SqlDatabaseResource : AzureResourceBase, IHasMetrics
{
    public string? ServerName { get; init; }
    public string? Edition { get; init; }
    public string? ServiceObjective { get; init; }
    public int? MaxSizeGb { get; init; }

    /// <summary>"DTU" or "vCore" — determined from the SKU tier at enrichment time.</summary>
    public string? PurchasingModel { get; init; }

    /// <summary>SKU capacity: DTU limit for DTU-based databases, or max vCores for vCore-based databases.</summary>
    public int? SkuCapacity { get; init; }

    /// <summary>Minimum vCores allocation for Serverless databases. Null for provisioned databases.</summary>
    public double? MinVCores { get; init; }

    /// <summary>
    /// Auto-pause delay in minutes for Serverless databases.
    /// -1 means auto-pause is disabled. Null for provisioned databases.
    /// </summary>
    public int? AutoPauseDelayMinutes { get; init; }

    /// <summary>
    /// Azure Hybrid Benefit licence type for vCore databases.
    /// <c>"LicenseIncluded"</c> means the SQL Server licence is charged at PAYG rates;
    /// <c>"BasePrice"</c> means AHUB is active (licence brought from on-premises).
    /// Null for DTU-based databases, which do not have a separable licence component.
    /// </summary>
    public string? LicenseType { get; init; }

    // Period-wide metric aggregates across the collection window (avg, p95, max per metric).
    // DTU-based tiers only.
    public double? DtuPercentAvg { get; init; }
    public double? DtuPercentP95 { get; init; }
    public double? DtuPercentMax { get; init; }

    // vCore-based tiers only.
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }
    public double? SqlInstanceCpuPercentAvg { get; init; }
    public double? SqlInstanceCpuPercentP95 { get; init; }
    public double? SqlInstanceCpuPercentMax { get; init; }
    public double? DataIoPercentAvg { get; init; }
    public double? DataIoPercentP95 { get; init; }
    public double? DataIoPercentMax { get; init; }

    // Both purchasing models.
    public double? StoragePercent { get; init; }
    public long? ConnectionsSuccessful { get; init; }
    public long? Deadlocks { get; init; }
    public DateTime? MetricsCollectedAt { get; init; }

    // Time-series data points collected during enrichment.
    // Not persisted on this entity — extracted by the collection pipeline and
    // written to ResourceMetricDataPoints. Ignored by EF Core.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
