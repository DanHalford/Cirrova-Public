using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.CognitiveServices;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;
using AzCognitiveServicesAccountResource = Azure.ResourceManager.CognitiveServices.CognitiveServicesAccountResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.cognitiveservices/accounts</c> ARM resources with kind, SKU,
/// endpoint, network posture, and Azure Monitor usage metrics (call volumes, latency,
/// errors, throttling, and token consumption for OpenAI accounts).
/// </summary>
public sealed class CognitiveServicesEnricher : IResourceEnricher
{
    private readonly ILogger<CognitiveServicesEnricher> _logger;

    public CognitiveServicesEnricher(ILogger<CognitiveServicesEnricher> logger)
    {
        _logger = logger;
    }

    // Internal metric names stored in ResourceMetricDataPoints
    public const string MetricTotalCalls      = "total_calls";
    public const string MetricSuccessfulCalls = "successful_calls";
    public const string MetricTotalErrors     = "total_errors";
    public const string MetricBlockedCalls    = "blocked_calls";
    public const string MetricTotalTokenCalls = "total_token_calls";
    public const string MetricLatencyMs       = "latency_ms";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.cognitiveservices/accounts";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var cogResource = client.GetCognitiveServicesAccountResource(
            AzCognitiveServicesAccountResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var account = await cogResource.GetAsync(cancellationToken: cancellationToken);
        var data = account.Value.Data;

        var kind                = data.Kind;
        var skuName             = data.Sku?.Name;
        var endpoint            = data.Properties?.Endpoint?.ToString();
        var publicNetworkAccess = data.Properties?.PublicNetworkAccess?.ToString();
        var customSubDomain     = data.Properties?.CustomSubDomainName;

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, kind, _logger, cancellationToken);

        return new CognitiveServicesResource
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

            Kind                 = kind,
            SkuName              = skuName,
            Endpoint             = endpoint,
            PublicNetworkAccess  = publicNetworkAccess,
            CustomSubDomainName  = customSubDomain,

            TotalCallsTotal      = scalars.TotalCalls,
            SuccessfulCallsTotal = scalars.SuccessfulCalls,
            TotalErrorsTotal     = scalars.TotalErrors,
            BlockedCallsTotal    = scalars.BlockedCalls,
            TotalTokenCallsTotal = scalars.TotalTokenCalls,
            LatencyAvg           = scalars.LatencyAvg,
            LatencyP95           = scalars.LatencyP95,

            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(CogScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, string? kind, ILogger logger, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
        {
            logger.LogWarning("CognitiveServicesEnricher: MetricsClient is not available for {ResourceId} — metrics will be skipped.", context.ArmResourceId);
            return (EmptyScalars, [], null);
        }

        // Azure OpenAI accounts use "TokenTransaction" instead of "TotalTokenCalls".
        var isOpenAi           = string.Equals(kind, "OpenAI", StringComparison.OrdinalIgnoreCase);
        var tokenMetricName    = isOpenAi ? "TokenTransaction" : "TotalTokenCalls";

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "TotalCalls",
                    "SuccessfulCalls",
                    "TotalErrors",
                    "BlockedCalls",
                    tokenMetricName,
                    "Latency",
                ],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations =
                    {
                        MetricAggregationType.Total,
                        MetricAggregationType.Average,
                        MetricAggregationType.Maximum,
                    }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTotalCalls,
                metrics, "TotalCalls", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricSuccessfulCalls,
                metrics, "SuccessfulCalls", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTotalErrors,
                metrics, "TotalErrors", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricBlockedCalls,
                metrics, "BlockedCalls", total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTotalTokenCalls,
                metrics, tokenMetricName, total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricLatencyMs,
                metrics, "Latency", avg: v => v.Average, max: v => v.Maximum);

            var scalars = new CogScalars(
                TotalCalls:      SumTotal(metrics, "TotalCalls"),
                SuccessfulCalls: SumTotal(metrics, "SuccessfulCalls"),
                TotalErrors:     SumTotal(metrics, "TotalErrors"),
                BlockedCalls:    SumTotal(metrics, "BlockedCalls"),
                TotalTokenCalls: SumTotal(metrics, tokenMetricName),
                LatencyAvg:      MetricSeriesAggregates.PeriodAverage(metrics, "Latency"),
                LatencyP95:      MetricSeriesAggregates.PeriodP95(metrics, "Latency"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "CognitiveServicesEnricher: Failed to fetch Azure Monitor metrics for {ResourceId}.", context.ArmResourceId);
            return (EmptyScalars, [], null);
        }
    }

    /// <summary>
    /// Sums the <c>Total</c> aggregation across all time-series buckets for a given metric.
    /// Returns null when no data is available (metric not supported for this service kind).
    /// </summary>
    private static double? SumTotal(IReadOnlyList<MetricResult> metrics, string azureMetricName)
    {
        var values = metrics
            .FirstOrDefault(m => m.Name.Equals(azureMetricName, StringComparison.OrdinalIgnoreCase))
            ?.TimeSeries.FirstOrDefault()?.Values;

        if (values is null || values.Count == 0) return null;

        var hasAny = false;
        var sum    = 0.0;
        foreach (var v in values)
        {
            if (v.Total.HasValue)
            {
                sum    += v.Total.Value;
                hasAny  = true;
            }
        }

        return hasAny ? sum : null;
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg   = null,
        Func<MetricValue, double?>? max   = null,
        Func<MetricValue, double?>? total = null)
    {
        var series = metrics
            .FirstOrDefault(m => m.Name.Equals(azureMetricName, StringComparison.OrdinalIgnoreCase))
            ?.TimeSeries.FirstOrDefault()?.Values;

        if (series is null) return;

        foreach (var value in series)
        {
            var avgVal   = avg?.Invoke(value);
            var maxVal   = max?.Invoke(value);
            var totalVal = total?.Invoke(value);

            if (avgVal is null && maxVal is null && totalVal is null) continue;

            points.Add(new ResourceMetricDataPoint
            {
                ResourceArmId = armResourceId,
                MetricName    = metricName,
                PeriodStart   = value.TimeStamp.UtcDateTime,
                PeriodEnd     = value.TimeStamp.UtcDateTime.Add(TimeSpan.FromHours(1)),
                Average       = avgVal,
                Maximum       = maxVal,
                Total         = totalVal,
            });
        }
    }

    private static readonly CogScalars EmptyScalars =
        new(null, null, null, null, null, null, null);

    private record CogScalars(
        double? TotalCalls,
        double? SuccessfulCalls,
        double? TotalErrors,
        double? BlockedCalls,
        double? TotalTokenCalls,
        double? LatencyAvg,
        double? LatencyP95);
}
