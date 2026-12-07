using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.ContainerService;
using Azure.ResourceManager.ContainerService.Models;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;
using AzAksResource = Azure.ResourceManager.ContainerService.ContainerServiceManagedClusterResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.containerservice/managedclusters</c> ARM resources with
/// Kubernetes version, node pool configuration, network plugin, and Azure Monitor
/// platform metrics (CPU %, memory %, node count).
///
/// Metrics are queried over a rolling lookback window at 1-hour granularity.
/// Note: <c>node_cpu_usage_percentage</c> and <c>node_memory_rss_percentage</c> are
/// platform metrics that do not require Container Insights to be enabled.
/// Node count is derived from <c>kube_node_status_condition</c> filtered to
/// <c>condition=Ready, status=true</c>; <c>cluster_node_count</c> was removed from the AKS metrics API.
/// </summary>
public sealed class AksClusterEnricher(ILogger<AksClusterEnricher> logger) : IResourceEnricher
{
    // Standardised metric names written to ResourceMetricDataPoints.
    public const string MetricCpuPercent        = "cpu_percent";
    public const string MetricMemoryRssPercent  = "memory_rss_percent";
    public const string MetricNodeCount         = "node_count";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.containerservice/managedclusters";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        string? kubernetesVersion = null;
        string? provisioningState = null;
        int? nodePoolCount = null;
        string? systemNodePoolVmSize = null;
        string? networkPlugin = null;

        try
        {
            var resourceId = AzAksResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName);

            var clusterResource = client.GetContainerServiceManagedClusterResource(resourceId);
            var cluster = await clusterResource.GetAsync(cancellationToken: cancellationToken);
            var data = cluster.Value.Data;

            kubernetesVersion = data.KubernetesVersion;
            provisioningState = data.ProvisioningState;
            nodePoolCount     = data.AgentPoolProfiles?.Count;

            var systemPool = data.AgentPoolProfiles?
                .FirstOrDefault(p => p.Mode == AgentPoolMode.System);
            systemNodePoolVmSize = systemPool?.VmSize;

            networkPlugin = data.NetworkProfile?.NetworkPlugin?.ToString();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "AksClusterEnricher: failed to retrieve cluster properties for {ResourceId}",
                context.ArmResourceId);
        }

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, logger, cancellationToken);

        return new AksClusterResource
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
            KubernetesVersion    = kubernetesVersion,
            ProvisioningState    = provisioningState,
            NodePoolCount        = nodePoolCount,
            SystemNodePoolVmSize = systemNodePoolVmSize,
            NetworkPlugin        = networkPlugin,
            CpuPercentAvg        = scalars.CpuAvg,
            CpuPercentP95        = scalars.CpuP95,
            CpuPercentMax        = scalars.CpuMax,
            MemoryRssPercentAvg  = scalars.MemAvg,
            MemoryRssPercentP95  = scalars.MemP95,
            MemoryRssPercentMax  = scalars.MemMax,
            NodeCountAvg         = scalars.NodeCountAvg,
            NodeCountMax         = scalars.NodeCountMax,
            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(AksScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, ILogger logger, CancellationToken ct)
    {
        var empty = new AksScalars(null, null, null, null, null, null, null, null);
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (empty, [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;
            var timeRange   = new QueryTimeRange(windowStart, windowEnd);

            var usageResponse = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "node_cpu_usage_percentage",
                    "node_memory_rss_percentage",
                ],
                new MetricsQueryOptions
                {
                    TimeRange    = timeRange,
                    Granularity  = context.MetricsGranularity,
                    Aggregations =
                    {
                        MetricAggregationType.Average,
                        MetricAggregationType.Maximum,
                    }
                },
                ct);

            // kube_node_status_condition needs a dimension filter to isolate ready nodes;
            // queried separately to avoid the filter affecting CPU/memory results.
            var nodeCountResponse = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["kube_node_status_condition"],
                new MetricsQueryOptions
                {
                    TimeRange    = timeRange,
                    Granularity  = context.MetricsGranularity,
                    Filter       = "condition eq 'Ready' and status eq 'true'",
                    Aggregations =
                    {
                        MetricAggregationType.Average,
                        MetricAggregationType.Maximum,
                    }
                },
                ct);

            var usageMetrics    = usageResponse.Value.Metrics;
            var nodeMetrics     = nodeCountResponse.Value.Metrics;
            var dataPoints      = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                usageMetrics, "node_cpu_usage_percentage",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricMemoryRssPercent,
                usageMetrics, "node_memory_rss_percentage",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNodeCount,
                nodeMetrics, "kube_node_status_condition",
                avg: v => v.Average, max: v => v.Maximum);

            var scalars = new AksScalars(
                CpuAvg       : MetricSeriesAggregates.PeriodAverage(usageMetrics, "node_cpu_usage_percentage"),
                CpuP95       : MetricSeriesAggregates.PeriodP95(usageMetrics, "node_cpu_usage_percentage"),
                CpuMax       : MetricSeriesAggregates.PeriodMax(usageMetrics, "node_cpu_usage_percentage"),
                MemAvg       : MetricSeriesAggregates.PeriodAverage(usageMetrics, "node_memory_rss_percentage"),
                MemP95       : MetricSeriesAggregates.PeriodP95(usageMetrics, "node_memory_rss_percentage"),
                MemMax       : MetricSeriesAggregates.PeriodMax(usageMetrics, "node_memory_rss_percentage"),
                NodeCountAvg : MetricSeriesAggregates.PeriodAverage(nodeMetrics, "kube_node_status_condition"),
                NodeCountMax : MetricSeriesAggregates.PeriodMax(nodeMetrics, "kube_node_status_condition"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "AksClusterEnricher: metrics query failed for {ResourceId}",
                context.ArmResourceId);
            return (empty, [], null);
        }
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg = null,
        Func<MetricValue, double?>? max = null)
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
            });
        }
    }

    private record AksScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvg, double? MemP95, double? MemMax,
        double? NodeCountAvg, double? NodeCountMax);
}
