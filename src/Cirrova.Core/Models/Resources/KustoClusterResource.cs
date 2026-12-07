using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

/// <summary>
/// Represents a Microsoft.Kusto/clusters resource enriched with SKU properties
/// and Azure Monitor performance metrics for the collection window.
/// </summary>
public class KustoClusterResource : AzureResourceBase, IHasMetrics
{
    // -------------------------------------------------------------------------
    // Static cluster properties
    // -------------------------------------------------------------------------

    /// <summary>SKU name, e.g. "Standard_D11_v2".</summary>
    public string? Sku { get; init; }

    /// <summary>SKU tier, e.g. "Standard".</summary>
    public string? Tier { get; init; }

    /// <summary>Cluster operational state, e.g. "Running".</summary>
    public string? State { get; init; }

    // -------------------------------------------------------------------------
    // CPU utilisation
    // -------------------------------------------------------------------------

    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }

    // -------------------------------------------------------------------------
    // Ingestion pipeline health
    // -------------------------------------------------------------------------

    public double? IngestionLatencySecAvg { get; init; }
    public double? IngestionLatencySecP95 { get; init; }
    public double? IngestionLatencySecMax { get; init; }

    /// <summary>Ratio of ingestion slots in use (0–1). Approaching 1 signals capacity pressure.</summary>
    public double? IngestionUtilizationAvg { get; init; }
    public double? IngestionUtilizationMax { get; init; }

    // -------------------------------------------------------------------------
    // Query performance
    // -------------------------------------------------------------------------

    /// <summary>Hot cache utilisation ratio (0–1). High values mean queries are hitting disk.</summary>
    public double? CacheUtilizationAvg { get; init; }
    public double? CacheUtilizationMax { get; init; }

    public double? QueryDurationMsAvg { get; init; }
    public double? QueryDurationMsP95 { get; init; }
    public double? QueryDurationMsMax { get; init; }

    /// <summary>Total throttled queries over the collection window.</summary>
    public double? ThrottledQueriesTotal { get; init; }

    // -------------------------------------------------------------------------
    // Materialized view health
    // -------------------------------------------------------------------------

    /// <summary>
    /// Age of the oldest materialized view in minutes.
    /// Directly tracks how stale ResourceMetricDataPointsMV is.
    /// </summary>
    public double? MaterializedViewAgeMinsAvg { get; init; }
    public double? MaterializedViewAgeMinsMax { get; init; }

    // -------------------------------------------------------------------------
    // IHasMetrics
    // -------------------------------------------------------------------------

    public DateTime? MetricsCollectedAt { get; init; }

    /// <summary>Time-series data points collected during enrichment. Not persisted on this entity.</summary>
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
