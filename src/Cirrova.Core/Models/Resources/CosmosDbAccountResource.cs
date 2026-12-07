using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Core.Models.Resources;

public class CosmosDbAccountResource : AzureResourceBase, IHasMetrics
{
    /// <summary>"SQL", "MongoDB", "Cassandra", "Gremlin", "Table" — derived from account capabilities.</summary>
    public string? ApiKind { get; init; }

    /// <summary>Default consistency level, e.g. "Session", "Strong", "Eventual".</summary>
    public string? ConsistencyLevel { get; init; }

    /// <summary>True when the account uses serverless capacity mode.</summary>
    public bool IsServerless { get; init; }

    /// <summary>Number of regions the account replicates to (including the primary).</summary>
    public int? GeoReplicationRegionCount { get; init; }

    // -----------------------------------------------------------------------
    // Metric aggregates across the collection window
    // -----------------------------------------------------------------------

    /// <summary>Total request units consumed over the lookback window.</summary>
    public double? TotalRequestUnitsTotal { get; init; }

    /// <summary>Average normalised RU consumption % (0–100) per hour. Null for serverless.</summary>
    public double? NormalizedRuConsumptionAvg { get; init; }

    /// <summary>Peak normalised RU consumption % across the lookback window. Null for serverless.</summary>
    public double? NormalizedRuConsumptionMax { get; init; }

    /// <summary>Average data storage in gigabytes over the lookback window.</summary>
    public double? DataUsageGbAvg { get; init; }

    public DateTime? MetricsCollectedAt { get; init; }

    // Not persisted — extracted by the collection pipeline after enrichment.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
