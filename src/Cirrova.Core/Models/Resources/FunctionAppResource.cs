using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

public class FunctionAppResource : AzureResourceBase, IHasMetrics
{
    public string? AppServicePlanName { get; init; }

    /// <summary>Pricing tier, e.g. "Consumption (Y1)", "Premium (EP1)", "Standard (S1)".</summary>
    public string? PricingTier { get; init; }

    /// <summary>ARM Kind value, e.g. "functionapp", "functionapp,linux".</summary>
    public string? Kind { get; init; }

    // Period-wide CPU aggregates.
    public double? CpuPercentAvg { get; init; }
    public double? CpuPercentP95 { get; init; }
    public double? CpuPercentMax { get; init; }

    // Period-wide memory aggregates (MB).
    public double? MemoryWorkingSetMbAvg { get; init; }
    public double? MemoryWorkingSetMbP95 { get; init; }
    public double? MemoryWorkingSetMbMax { get; init; }

    /// <summary>Total function executions in the collection window.</summary>
    public long? FunctionExecutionCountTotal { get; init; }

    /// <summary>
    /// Total function execution units (MB·milliseconds) in the collection window.
    /// Primary billing metric for Consumption plan; indicates whether allocated memory
    /// is efficiently utilised relative to execution time.
    /// </summary>
    public double? FunctionExecutionUnitsTotal { get; init; }

    public DateTime? MetricsCollectedAt { get; init; }

    // Transient — extracted by the collection pipeline, not persisted on this entity.
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
