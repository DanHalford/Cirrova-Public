using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Compute;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzVmssResource = Azure.ResourceManager.Compute.VirtualMachineScaleSetResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.compute/virtualmachinescalesets</c> ARM resources with OS type,
/// SKU name, and Azure Monitor aggregate performance metrics (CPU %, network throughput).
/// </summary>
public sealed class VirtualMachineScaleSetEnricher : IResourceEnricher
{
    public const string MetricCpuPercent  = "cpu_percent";
    public const string MetricNetworkIn   = "network_in_mb";
    public const string MetricNetworkOut  = "network_out_mb";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.compute/virtualmachinescalesets";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var vmssResource = client.GetVirtualMachineScaleSetResource(
            AzVmssResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var vmss = await vmssResource.GetAsync(cancellationToken: cancellationToken);

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.VirtualMachineScaleSetResource
        {
            Id               = b.Id,

            SubscriptionId   = b.SubscriptionId,
            SubscriptionName = b.SubscriptionName,
            ResourceGroup    = b.ResourceGroup,
            ResourceGroupId  = b.ResourceGroupId,
            Name             = b.Name,
            ArmResourceType  = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location         = b.Location,
            ArmResourceId    = b.ArmResourceId,
            CollectedTags    = b.Tags,
            OsType           = vmss.Value.Data.VirtualMachineProfile?.StorageProfile?.OSDisk?.OSType?.ToString(),
            SkuName          = vmss.Value.Data.Sku?.Name,
            LicenseType      = vmss.Value.Data.VirtualMachineProfile?.LicenseType,
            CpuPercentAvg    = scalars.CpuAvg,
            CpuPercentP95    = scalars.CpuP95,
            CpuPercentMax    = scalars.CpuMax,
            NetworkInMbTotal  = scalars.NetworkInMbTotal,
            NetworkOutMbTotal = scalars.NetworkOutMbTotal,
            MetricsCollectedAt = collectedAt,
            MetricDataPoints   = dataPoints,
        };
    }

    private static async Task<(VmssScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new VmssScalars(null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "Percentage CPU",
                    "Network In Total",
                    "Network Out Total",
                ],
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
                metrics, "Percentage CPU",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNetworkIn,
                metrics, "Network In Total",
                total: v => BytesToMb(v.Total));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNetworkOut,
                metrics, "Network Out Total",
                total: v => BytesToMb(v.Total));

            var scalars = new VmssScalars(
                CpuAvg           : MetricSeriesAggregates.PeriodAverage(metrics, "Percentage CPU"),
                CpuP95           : MetricSeriesAggregates.PeriodP95(metrics, "Percentage CPU"),
                CpuMax           : MetricSeriesAggregates.PeriodMax(metrics, "Percentage CPU"),
                NetworkInMbTotal : BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "Network In Total")),
                NetworkOutMbTotal: BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "Network Out Total")));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new VmssScalars(null, null, null, null, null), [], null);
        }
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

    private static double? BytesToMb(double? bytes) => bytes.HasValue ? Math.Round(bytes.Value / (1024 * 1024), 2) : null;

    private record VmssScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? NetworkInMbTotal, double? NetworkOutMbTotal);
}
