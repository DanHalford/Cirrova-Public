using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.AppService;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzWebSiteResource = Azure.ResourceManager.AppService.WebSiteResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.web/sites</c> ARM resources.
///
/// Detects the ARM <c>Kind</c> property at enrichment time and dispatches to the
/// appropriate resource model:
/// <list type="bullet">
///   <item>Kind contains "functionapp" → <see cref="FunctionAppResource"/></item>
///   <item>All other sites → <see cref="AppServiceResource"/></item>
/// </list>
///
/// Metrics are queried over a rolling 24-hour window at 1-hour granularity.
/// </summary>
public sealed class AppServiceEnricher : IResourceEnricher
{
    // ── Standardised metric names (shared by both web apps and function apps) ──
    public const string MetricCpuPercent         = "cpu_percent";
    public const string MetricMemoryWorkingSetMb = "memory_working_set_mb";

    // ── Web app–specific metric names ──
    public const string MetricRequests       = "requests";
    public const string MetricResponseTimeMs = "response_time_ms";

    // ── Function app–specific metric names ──
    public const string MetricFunctionExecutionCount = "function_execution_count";
    public const string MetricFunctionExecutionUnits = "function_execution_units";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.web/sites";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var siteResource = client.GetWebSiteResource(
            AzWebSiteResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var site = await siteResource.GetAsync(cancellationToken: cancellationToken);

        var kind = site.Value.Data.Kind ?? string.Empty;

        if (kind.Contains("functionapp", StringComparison.OrdinalIgnoreCase))
            return await EnrichFunctionAppAsync(client, site, b, context, cancellationToken);

        return await EnrichWebAppAsync(client, site, b, context, cancellationToken);
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Web app enrichment (original behaviour)
    // ─────────────────────────────────────────────────────────────────────────

    private static async Task<AppServiceResource> EnrichWebAppAsync(
        ArmClient client,
        Azure.Response<AzWebSiteResource> site,
        ResourceBuilder.BaseFields b,
        ResourceEnrichmentContext context,
        CancellationToken ct)
    {
        var planId = site.Value.Data.AppServicePlanId;
        string? planName = planId?.Name;

        string? pricingTier = null;
        if (planId is not null)
        {
            var planResource = client.GetAppServicePlanResource(planId);
            var plan = await planResource.GetAsync(cancellationToken: ct);

            var tier    = plan.Value.Data.Sku?.Tier;
            var skuName = plan.Value.Data.Sku?.Name;
            pricingTier = (tier is not null && skuName is not null) ? $"{tier} ({skuName})"
                        : tier ?? skuName;
        }

        var (scalars, dataPoints, collectedAt) = await FetchWebAppMetricsAsync(context, ct);

        return new AppServiceResource
        {
            Id                    = b.Id,
            SubscriptionId        = b.SubscriptionId,
            SubscriptionName      = b.SubscriptionName,
            ResourceGroup         = b.ResourceGroup,
            ResourceGroupId       = b.ResourceGroupId,
            Name                  = b.Name,
            ArmResourceType       = b.ArmResourceType,
            ResourceTypeFriendly  = b.ResourceTypeFriendly,
            Location              = b.Location,
            ArmResourceId         = b.ArmResourceId,
            CollectedTags         = b.Tags,
            AppServicePlanName    = planName,
            PricingTier           = pricingTier,
            CpuPercentAvg         = scalars.CpuAvg,
            CpuPercentP95         = scalars.CpuP95,
            CpuPercentMax         = scalars.CpuMax,
            MemoryWorkingSetMbAvg = scalars.MemAvgMb,
            MemoryWorkingSetMbP95 = scalars.MemP95Mb,
            MemoryWorkingSetMbMax = scalars.MemMaxMb,
            RequestsPerHour       = scalars.Requests,
            AverageResponseTimeMs = scalars.ResponseTimeMs,
            MetricsCollectedAt    = collectedAt,
            MetricDataPoints      = dataPoints,
        };
    }

    private static async Task<(WebAppScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchWebAppMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new WebAppScalars(null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["CpuTime", "MemoryWorkingSet", "Requests", "AverageResponseTime"],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Average, MetricAggregationType.Maximum, MetricAggregationType.Minimum, MetricAggregationType.Total }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                metrics, "CpuTime",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricMemoryWorkingSetMb,
                metrics, "MemoryWorkingSet",
                avg: v => BytesToMb(v.Average), max: v => BytesToMb(v.Maximum));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricRequests,
                metrics, "Requests",
                total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricResponseTimeMs,
                metrics, "AverageResponseTime",
                avg: v => SecondsToMs(v.Average));

            var scalars = new WebAppScalars(
                CpuAvg        : MetricSeriesAggregates.PeriodAverage(metrics, "CpuTime"),
                CpuP95        : MetricSeriesAggregates.PeriodP95(metrics, "CpuTime"),
                CpuMax        : MetricSeriesAggregates.PeriodMax(metrics, "CpuTime"),
                MemAvgMb      : BytesToMb(MetricSeriesAggregates.PeriodAverage(metrics, "MemoryWorkingSet")),
                MemP95Mb      : BytesToMb(MetricSeriesAggregates.PeriodP95(metrics, "MemoryWorkingSet")),
                MemMaxMb      : BytesToMb(MetricSeriesAggregates.PeriodMax(metrics, "MemoryWorkingSet")),
                Requests      : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "Requests"),
                ResponseTimeMs: SecondsToMs(MetricSeriesAggregates.PeriodAverage(metrics, "AverageResponseTime")));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new WebAppScalars(null, null, null, null, null, null, null, null), [], null);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Function app enrichment
    // ─────────────────────────────────────────────────────────────────────────

    private static async Task<FunctionAppResource> EnrichFunctionAppAsync(
        ArmClient client,
        Azure.Response<AzWebSiteResource> site,
        ResourceBuilder.BaseFields b,
        ResourceEnrichmentContext context,
        CancellationToken ct)
    {
        var planId = site.Value.Data.AppServicePlanId;
        string? planName = planId?.Name;

        string? pricingTier = null;
        if (planId is not null)
        {
            var planResource = client.GetAppServicePlanResource(planId);
            var plan = await planResource.GetAsync(cancellationToken: ct);

            var tier    = plan.Value.Data.Sku?.Tier;
            var skuName = plan.Value.Data.Sku?.Name;
            pricingTier = (tier is not null && skuName is not null) ? $"{tier} ({skuName})"
                        : tier ?? skuName;
        }

        var kind = site.Value.Data.Kind ?? string.Empty;
        var (scalars, dataPoints, collectedAt) = await FetchFunctionAppMetricsAsync(context, ct);

        return new FunctionAppResource
        {
            Id                          = b.Id,
            SubscriptionId              = b.SubscriptionId,
            SubscriptionName            = b.SubscriptionName,
            ResourceGroup               = b.ResourceGroup,
            ResourceGroupId             = b.ResourceGroupId,
            Name                        = b.Name,
            ArmResourceType             = b.ArmResourceType,
            ResourceTypeFriendly        = "Function App",
            Location                    = b.Location,
            ArmResourceId               = b.ArmResourceId,
            CollectedTags               = b.Tags,
            AppServicePlanName          = planName,
            PricingTier                 = pricingTier,
            Kind                        = kind,
            CpuPercentAvg               = scalars.CpuAvg,
            CpuPercentP95               = scalars.CpuP95,
            CpuPercentMax               = scalars.CpuMax,
            MemoryWorkingSetMbAvg       = scalars.MemAvgMb,
            MemoryWorkingSetMbP95       = scalars.MemP95Mb,
            MemoryWorkingSetMbMax       = scalars.MemMaxMb,
            FunctionExecutionCountTotal = scalars.ExecutionCount,
            FunctionExecutionUnitsTotal = scalars.ExecutionUnits,
            MetricsCollectedAt          = collectedAt,
            MetricDataPoints            = dataPoints,
        };
    }

    private static async Task<(FunctionAppScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchFunctionAppMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new FunctionAppScalars(null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["CpuTime", "MemoryWorkingSet", "FunctionExecutionCount", "FunctionExecutionUnits"],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Average, MetricAggregationType.Maximum, MetricAggregationType.Total }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                metrics, "CpuTime",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricMemoryWorkingSetMb,
                metrics, "MemoryWorkingSet",
                avg: v => BytesToMb(v.Average), max: v => BytesToMb(v.Maximum));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricFunctionExecutionCount,
                metrics, "FunctionExecutionCount",
                total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricFunctionExecutionUnits,
                metrics, "FunctionExecutionUnits",
                total: v => v.Total);

            var scalars = new FunctionAppScalars(
                CpuAvg        : MetricSeriesAggregates.PeriodAverage(metrics, "CpuTime"),
                CpuP95        : MetricSeriesAggregates.PeriodP95(metrics, "CpuTime"),
                CpuMax        : MetricSeriesAggregates.PeriodMax(metrics, "CpuTime"),
                MemAvgMb      : BytesToMb(MetricSeriesAggregates.PeriodAverage(metrics, "MemoryWorkingSet")),
                MemP95Mb      : BytesToMb(MetricSeriesAggregates.PeriodP95(metrics, "MemoryWorkingSet")),
                MemMaxMb      : BytesToMb(MetricSeriesAggregates.PeriodMax(metrics, "MemoryWorkingSet")),
                ExecutionCount: (long?)MetricSeriesAggregates.PeriodTotal(metrics, "FunctionExecutionCount"),
                ExecutionUnits: MetricSeriesAggregates.PeriodTotal(metrics, "FunctionExecutionUnits"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new FunctionAppScalars(null, null, null, null, null, null, null, null), [], null);
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // Shared helpers
    // ─────────────────────────────────────────────────────────────────────────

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
            points.Add(new ResourceMetricDataPoint
            {
                ResourceArmId = armResourceId,
                MetricName    = metricName,
                PeriodStart   = value.TimeStamp.UtcDateTime,
                PeriodEnd     = value.TimeStamp.UtcDateTime.Add(TimeSpan.FromHours(1)),
                Average       = avg?.Invoke(value),
                Maximum       = max?.Invoke(value),
                Total         = total?.Invoke(value),
            });
        }
    }

    private static double? BytesToMb(double? bytes)     => bytes.HasValue ? Math.Round(bytes.Value / (1024 * 1024), 2) : null;
    private static double? SecondsToMs(double? seconds) => seconds.HasValue ? Math.Round(seconds.Value * 1000, 2) : null;

    private record WebAppScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvgMb, double? MemP95Mb, double? MemMaxMb,
        long? Requests, double? ResponseTimeMs);

    private record FunctionAppScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvgMb, double? MemP95Mb, double? MemMaxMb,
        long? ExecutionCount, double? ExecutionUnits);
}
