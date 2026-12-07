using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Compute;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzManagedDiskResource = Azure.ResourceManager.Compute.ManagedDiskResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.compute/disks</c> ARM resources with storage type, disk size,
/// provisioned IOPS/throughput limits, and Azure Monitor read/write performance metrics.
/// </summary>
public sealed class ManagedDiskEnricher : IResourceEnricher
{
    public const string MetricReadOpsPerSec   = "disk_read_ops_per_sec";
    public const string MetricWriteOpsPerSec  = "disk_write_ops_per_sec";
    public const string MetricReadBytesPerSec = "disk_read_bytes_per_sec";
    public const string MetricWriteBytesPerSec = "disk_write_bytes_per_sec";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.compute/disks";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var diskResource = client.GetManagedDiskResource(
            AzManagedDiskResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var disk = await diskResource.GetAsync(cancellationToken: cancellationToken);

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.ManagedDiskResource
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
            StorageType      = disk.Value.Data.Sku?.Name?.ToString(),
            SizeGb           = disk.Value.Data.DiskSizeGB,
            DiskState        = disk.Value.Data.DiskState?.ToString(),
            ReadOpsPerSecAvg    = scalars.ReadOpsAvg,
            ReadOpsPerSecP95    = scalars.ReadOpsP95,
            WriteOpsPerSecAvg   = scalars.WriteOpsAvg,
            WriteOpsPerSecP95   = scalars.WriteOpsP95,
            ReadBytesPerSecAvg  = scalars.ReadBytesAvg,
            ReadBytesPerSecP95  = scalars.ReadBytesP95,
            WriteBytesPerSecAvg = scalars.WriteBytesAvg,
            WriteBytesPerSecP95 = scalars.WriteBytesP95,
            MetricsCollectedAt  = collectedAt,
            MetricDataPoints    = dataPoints,
        };
    }

    private static async Task<(DiskScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new DiskScalars(null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "Composite Disk Read Operations/sec",
                    "Composite Disk Write Operations/sec",
                    "Composite Disk Read Bytes/sec",
                    "Composite Disk Write Bytes/sec"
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

            AddDataPoints(dataPoints, context.ArmResourceId, MetricReadOpsPerSec,
                metrics, "Composite Disk Read Operations/sec", avg: v => v.Average);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricWriteOpsPerSec,
                metrics, "Composite Disk Write Operations/sec", avg: v => v.Average);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricReadBytesPerSec,
                metrics, "Composite Disk Read Bytes/sec", avg: v => v.Average);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricWriteBytesPerSec,
                metrics, "Composite Disk Write Bytes/sec", avg: v => v.Average);

            var scalars = new DiskScalars(
                ReadOpsAvg   : MetricSeriesAggregates.PeriodAverage(metrics, "Composite Disk Read Operations/sec"),
                ReadOpsP95   : MetricSeriesAggregates.PeriodP95(metrics, "Composite Disk Read Operations/sec"),
                WriteOpsAvg  : MetricSeriesAggregates.PeriodAverage(metrics, "Composite Disk Write Operations/sec"),
                WriteOpsP95  : MetricSeriesAggregates.PeriodP95(metrics, "Composite Disk Write Operations/sec"),
                ReadBytesAvg : MetricSeriesAggregates.PeriodAverage(metrics, "Composite Disk Read Bytes/sec"),
                ReadBytesP95 : MetricSeriesAggregates.PeriodP95(metrics, "Composite Disk Read Bytes/sec"),
                WriteBytesAvg: MetricSeriesAggregates.PeriodAverage(metrics, "Composite Disk Write Bytes/sec"),
                WriteBytesP95: MetricSeriesAggregates.PeriodP95(metrics, "Composite Disk Write Bytes/sec"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new DiskScalars(null, null, null, null, null, null, null, null), [], null);
        }
    }

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg = null)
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
            });
        }
    }

    private record DiskScalars(
        double? ReadOpsAvg, double? ReadOpsP95,
        double? WriteOpsAvg, double? WriteOpsP95,
        double? ReadBytesAvg, double? ReadBytesP95,
        double? WriteBytesAvg, double? WriteBytesP95);
}
