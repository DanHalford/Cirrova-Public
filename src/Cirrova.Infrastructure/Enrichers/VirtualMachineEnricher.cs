using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Compute;
using Azure.ResourceManager.Network;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzVirtualMachineResource = Azure.ResourceManager.Compute.VirtualMachineResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.compute/virtualmachines</c> ARM resources with OS type, VM size,
/// power state, any attached public IP address, and Azure Monitor performance metrics.
///
/// Metrics are queried over a rolling 24-hour window at 1-hour granularity, producing
/// one <see cref="ResourceMetricDataPoint"/> per metric per hour for time-series graphing.
/// Current-state scalar fields are derived from the most recent non-null hourly bucket.
/// </summary>
public sealed class VirtualMachineEnricher : IResourceEnricher
{
    // Standardised metric names written to ResourceMetricDataPoints.
    public const string MetricCpuPercent           = "cpu_percent";
    public const string MetricAvailableMemoryMb    = "available_memory_mb";
    public const string MetricDiskReadOps          = "disk_read_ops_per_sec";
    public const string MetricDiskWriteOps         = "disk_write_ops_per_sec";
    public const string MetricDiskReadBytes        = "disk_read_bytes_per_sec";
    public const string MetricDiskWriteBytes       = "disk_write_bytes_per_sec";
    public const string MetricNetworkIn            = "network_in_mb";
    public const string MetricNetworkOut           = "network_out_mb";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.compute/virtualmachines";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var vmResource = client.GetVirtualMachineResource(
            AzVirtualMachineResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var vm = await vmResource.GetAsync(cancellationToken: cancellationToken);

        // Power state — retrieved from the instance view
        string? status = null;
        try
        {
            var instanceView = await vmResource.InstanceViewAsync(cancellationToken: cancellationToken);
            status = instanceView.Value.Statuses
                ?.FirstOrDefault(s => s.Code?.StartsWith("PowerState/", StringComparison.OrdinalIgnoreCase) == true)
                ?.DisplayStatus;
        }
        catch
        {
            // Non-fatal — leave status null
        }

        // First attached public IP address — resolved via NIC → IP config → public IP resource
        string? publicIpAddress = null;
        try
        {
            var nicRefs = vm.Value.Data.NetworkProfile?.NetworkInterfaces;
            if (nicRefs is not null)
            {
                foreach (var nicRef in nicRefs)
                {
                    if (nicRef.Id is null) continue;
                    var nic = await client.GetNetworkInterfaceResource(nicRef.Id).GetAsync(cancellationToken: cancellationToken);
                    foreach (var ipConfig in nic.Value.Data.IPConfigurations ?? [])
                    {
                        var pipId = ipConfig.PublicIPAddress?.Id;
                        if (pipId is null) continue;
                        var pip = await client.GetPublicIPAddressResource(pipId).GetAsync(cancellationToken: cancellationToken);
                        if (!string.IsNullOrWhiteSpace(pip.Value.Data.IPAddress))
                        {
                            publicIpAddress = pip.Value.Data.IPAddress;
                            break;
                        }
                    }
                    if (publicIpAddress is not null) break;
                }
            }
        }
        catch
        {
            // Non-fatal — leave publicIpAddress null
        }

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.VirtualMachineResource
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
            OsType           = vm.Value.Data.StorageProfile?.OSDisk?.OSType?.ToString(),
            VmSize           = vm.Value.Data.HardwareProfile?.VmSize?.ToString(),
            Status           = status,
            PublicIpAddress  = publicIpAddress,
            LicenseType      = vm.Value.Data.LicenseType,
            CpuPercentAvg            = scalars.CpuAvg,
            CpuPercentP95            = scalars.CpuP95,
            CpuPercentMax            = scalars.CpuMax,
            AvailableMemoryMbAvg     = scalars.MemAvgMb,
            AvailableMemoryMbP95     = scalars.MemP95Mb,
            AvailableMemoryMbMin     = scalars.MemMinMb,
            DiskReadOpsPerSecAvg     = scalars.DiskReadOpsAvg,
            DiskReadOpsPerSecP95     = scalars.DiskReadOpsP95,
            DiskWriteOpsPerSecAvg    = scalars.DiskWriteOpsAvg,
            DiskWriteOpsPerSecP95    = scalars.DiskWriteOpsP95,
            DiskReadBytesPerSecAvg   = scalars.DiskReadBytesAvg,
            DiskReadBytesPerSecP95   = scalars.DiskReadBytesP95,
            DiskWriteBytesPerSecAvg  = scalars.DiskWriteBytesAvg,
            DiskWriteBytesPerSecP95  = scalars.DiskWriteBytesP95,
            NetworkInMbTotal         = scalars.NetworkInMbTotal,
            NetworkOutMbTotal        = scalars.NetworkOutMbTotal,
            MetricsCollectedAt       = collectedAt,
            MetricDataPoints         = dataPoints,
        };
    }

    private static async Task<(VmScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new VmScalars(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                [
                    "Percentage CPU",
                    "Available Memory Bytes",
                    "Disk Read Operations/Sec",
                    "Disk Write Operations/Sec",
                    "Disk Read Bytes",
                    "Disk Write Bytes",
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

            AddDataPoints(dataPoints, context.ArmResourceId, MetricAvailableMemoryMb,
                metrics, "Available Memory Bytes",
                avg: v => BytesToMb(v.Average), min: v => BytesToMb(v.Minimum));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDiskReadOps,
                metrics, "Disk Read Operations/Sec",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDiskWriteOps,
                metrics, "Disk Write Operations/Sec",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDiskReadBytes,
                metrics, "Disk Read Bytes",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDiskWriteBytes,
                metrics, "Disk Write Bytes",
                avg: v => v.Average, max: v => v.Maximum);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNetworkIn,
                metrics, "Network In Total",
                total: v => BytesToMb(v.Total));

            AddDataPoints(dataPoints, context.ArmResourceId, MetricNetworkOut,
                metrics, "Network Out Total",
                total: v => BytesToMb(v.Total));

            var scalars = new VmScalars(
                CpuAvg           : MetricSeriesAggregates.PeriodAverage(metrics, "Percentage CPU"),
                CpuP95           : MetricSeriesAggregates.PeriodP95(metrics, "Percentage CPU"),
                CpuMax           : MetricSeriesAggregates.PeriodMax(metrics, "Percentage CPU"),
                MemAvgMb         : BytesToMb(MetricSeriesAggregates.PeriodAverage(metrics, "Available Memory Bytes")),
                MemP95Mb         : BytesToMb(MetricSeriesAggregates.PeriodP95(metrics, "Available Memory Bytes")),
                MemMinMb         : BytesToMb(MetricSeriesAggregates.PeriodMin(metrics, "Available Memory Bytes")),
                DiskReadOpsAvg   : MetricSeriesAggregates.PeriodAverage(metrics, "Disk Read Operations/Sec"),
                DiskReadOpsP95   : MetricSeriesAggregates.PeriodP95(metrics, "Disk Read Operations/Sec"),
                DiskWriteOpsAvg  : MetricSeriesAggregates.PeriodAverage(metrics, "Disk Write Operations/Sec"),
                DiskWriteOpsP95  : MetricSeriesAggregates.PeriodP95(metrics, "Disk Write Operations/Sec"),
                DiskReadBytesAvg : MetricSeriesAggregates.PeriodAverage(metrics, "Disk Read Bytes"),
                DiskReadBytesP95 : MetricSeriesAggregates.PeriodP95(metrics, "Disk Read Bytes"),
                DiskWriteBytesAvg: MetricSeriesAggregates.PeriodAverage(metrics, "Disk Write Bytes"),
                DiskWriteBytesP95: MetricSeriesAggregates.PeriodP95(metrics, "Disk Write Bytes"),
                NetworkInMbTotal : BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "Network In Total")),
                NetworkOutMbTotal: BytesToMb(MetricSeriesAggregates.PeriodTotal(metrics, "Network Out Total")));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            // Metrics failure is non-fatal — return nulls and an empty data point list
            return (new VmScalars(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null, null), [], null);
        }
    }

    // -------------------------------------------------------------------------
    // Data point extraction
    // -------------------------------------------------------------------------

    private static void AddDataPoints(
        List<ResourceMetricDataPoint> points,
        string armResourceId,
        string metricName,
        IReadOnlyList<MetricResult> metrics,
        string azureMetricName,
        Func<MetricValue, double?>? avg   = null,
        Func<MetricValue, double?>? max   = null,
        Func<MetricValue, double?>? min   = null,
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
                Minimum       = min?.Invoke(value),
                Total         = total?.Invoke(value),
            });
        }
    }

    private static double? BytesToMb(double? bytes) => bytes.HasValue ? Math.Round(bytes.Value / (1024 * 1024), 2) : null;

    private record VmScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? MemAvgMb, double? MemP95Mb, double? MemMinMb,
        double? DiskReadOpsAvg, double? DiskReadOpsP95,
        double? DiskWriteOpsAvg, double? DiskWriteOpsP95,
        double? DiskReadBytesAvg, double? DiskReadBytesP95,
        double? DiskWriteBytesAvg, double? DiskWriteBytesP95,
        double? NetworkInMbTotal, double? NetworkOutMbTotal);
}
