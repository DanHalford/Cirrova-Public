using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Logic;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzLogicWorkflowResource = Azure.ResourceManager.Logic.LogicWorkflowResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.logic/workflows</c> ARM resources with the hosting plan, workflow state,
/// and Azure Monitor run-health metrics (run counts and action/trigger latency).
///
/// Metrics are queried over a rolling 24-hour window at 1-hour granularity, producing
/// one <see cref="ResourceMetricDataPoint"/> per metric per hour for time-series graphing.
/// </summary>
public sealed class LogicAppEnricher : IResourceEnricher
{
    public const string MetricRunsStarted   = "runs_started";
    public const string MetricRunsSucceeded = "runs_succeeded";
    public const string MetricRunsFailed    = "runs_failed";
    public const string MetricRunsThrottled = "runs_throttled";
    public const string MetricActionLatencyMs  = "action_latency_ms";
    public const string MetricTriggerLatencyMs = "trigger_latency_ms";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.logic/workflows";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var workflowResource = client.GetLogicWorkflowResource(
            AzLogicWorkflowResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var workflow = await workflowResource.GetAsync(cancellationToken: cancellationToken);

        var state = workflow.Value.Data.State?.ToString();

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new LogicAppResource
        {
            Id                   = b.Id,
            SubscriptionId       = b.SubscriptionId,
            SubscriptionName     = b.SubscriptionName,
            ResourceGroup        = b.ResourceGroup,
            ResourceGroupId      = b.ResourceGroupId,
            Name                 = b.Name,
            ArmResourceType      = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location             = b.Location,
            ArmResourceId        = b.ArmResourceId,
            CollectedTags        = b.Tags,
            Plan                 = workflow.Value.Data.Sku?.Name.ToString(),
            State                = state,
            RunsStartedTotal     = scalars.RunsStarted,
            RunsSucceededTotal   = scalars.RunsSucceeded,
            RunsFailedTotal      = scalars.RunsFailed,
            RunsThrottledTotal   = scalars.RunsThrottled,
            ActionLatencyAvgMs   = scalars.ActionLatencyMs,
            TriggerLatencyAvgMs  = scalars.TriggerLatencyMs,
            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(LogicAppScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new LogicAppScalars(null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["RunsStarted", "RunsSucceeded", "RunsFailed", "RunsThrottled",
                 "ActionLatencyInSeconds", "TriggerLatencyInSeconds"],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Total, MetricAggregationType.Average }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricRunsStarted,
                metrics, "RunsStarted", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricRunsSucceeded,
                metrics, "RunsSucceeded", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricRunsFailed,
                metrics, "RunsFailed", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricRunsThrottled,
                metrics, "RunsThrottled", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricActionLatencyMs,
                metrics, "ActionLatencyInSeconds",
                avg: v => SecondsToMs(v.Average));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTriggerLatencyMs,
                metrics, "TriggerLatencyInSeconds",
                avg: v => SecondsToMs(v.Average));

            var scalars = new LogicAppScalars(
                RunsStarted   : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "RunsStarted"),
                RunsSucceeded : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "RunsSucceeded"),
                RunsFailed    : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "RunsFailed"),
                RunsThrottled : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "RunsThrottled"),
                ActionLatencyMs : SecondsToMs(MetricSeriesAggregates.PeriodAverage(metrics, "ActionLatencyInSeconds")),
                TriggerLatencyMs: SecondsToMs(MetricSeriesAggregates.PeriodAverage(metrics, "TriggerLatencyInSeconds")));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new LogicAppScalars(null, null, null, null, null, null), [], null);
        }
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg   = null,
        Func<MetricValue, double?>? total = null)
    {
        var series = metrics
            .FirstOrDefault(m => m.Name.Equals(azureMetricName, StringComparison.OrdinalIgnoreCase))
            ?.TimeSeries.FirstOrDefault()?.Values;

        if (series is null) return;

        foreach (var value in series)
        {
            points.Add(new ResourceMetricDataPoint
            {
                ResourceArmId = armResourceId,
                MetricName    = metricName,
                PeriodStart   = value.TimeStamp.UtcDateTime,
                PeriodEnd     = value.TimeStamp.UtcDateTime.Add(TimeSpan.FromHours(1)),
                Average       = avg?.Invoke(value),
                Total         = total?.Invoke(value),
            });
        }
    }

    private static double? SecondsToMs(double? seconds)
        => seconds.HasValue ? Math.Round(seconds.Value * 1000, 2) : null;

    private record LogicAppScalars(
        long? RunsStarted, long? RunsSucceeded, long? RunsFailed, long? RunsThrottled,
        double? ActionLatencyMs, double? TriggerLatencyMs);
}
