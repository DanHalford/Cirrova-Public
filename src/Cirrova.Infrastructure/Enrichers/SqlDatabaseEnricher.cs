using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Sql;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using Microsoft.Extensions.Logging;
using AzSqlDatabaseResource = Azure.ResourceManager.Sql.SqlDatabaseResource;
using CoreSqlDatabaseResource = Cirrova.Core.Models.Resources.SqlDatabaseResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.sql/servers/databases</c> ARM resources with edition/tier info
/// and Azure Monitor performance metrics.
///
/// Metrics are queried over a rolling 24-hour window at 1-hour granularity, producing
/// one <see cref="ResourceMetricDataPoint"/> per metric per hour for time-series graphing.
/// Current-state scalar fields are derived from the most recent non-null hourly bucket.
/// </summary>
public sealed class SqlDatabaseEnricher(ILogger<SqlDatabaseEnricher> logger) : IResourceEnricher
{
    // Standardised metric names written to ResourceMetricDataPoints.
    public const string MetricCpuPercent            = "cpu_percent";
    public const string MetricSqlInstanceCpuPercent = "sql_instance_cpu_percent";
    public const string MetricDataIoPercent         = "data_io_percent";
    public const string MetricDtuPercent            = "dtu_percent";
    public const string MetricStoragePercent        = "storage_percent";
    public const string MetricConnectionsSuccessful = "connections_successful";
    public const string MetricDeadlocks             = "deadlocks";

    // SKU tiers that use the DTU purchasing model.
    private static readonly HashSet<string> DtuTiers = new(StringComparer.OrdinalIgnoreCase)
        { "Basic", "Standard", "Premium" };

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.sql/servers/databases";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var serverName = ParseServerName(context.ArmResourceId);

        string? edition = null;
        string? serviceObjective = null;
        int? maxSizeGb = null;
        int? skuCapacity = null;
        double? minVCores = null;
        int? autoPauseDelayMinutes = null;
        string? licenseType = null;

        if (serverName is not null)
        {
            try
            {
                var dbId = AzSqlDatabaseResource.CreateResourceIdentifier(
                    context.SubscriptionId,
                    context.ResourceGroupName,
                    serverName,
                    context.ResourceName);

                var dbResource = client.GetSqlDatabaseResource(dbId);
                var db = await dbResource.GetAsync(cancellationToken: cancellationToken);

                edition               = db.Value.Data.Sku?.Tier;
                serviceObjective      = db.Value.Data.Sku?.Name;
                maxSizeGb             = db.Value.Data.MaxSizeBytes.HasValue
                                          ? (int)(db.Value.Data.MaxSizeBytes.Value / (1024L * 1024 * 1024))
                                          : null;
                skuCapacity           = db.Value.Data.Sku?.Capacity;
                minVCores             = db.Value.Data.MinCapacity;
                autoPauseDelayMinutes = db.Value.Data.AutoPauseDelay;
                licenseType           = db.Value.Data.LicenseType?.ToString();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex,
                    "SqlDatabaseEnricher: failed to retrieve SKU details for {ResourceId}; purchasing model will default to vCore",
                    context.ArmResourceId);
            }
        }

        var purchasingModel = edition is not null && DtuTiers.Contains(edition) ? "DTU" : "vCore";
        logger.LogDebug(
            "SqlDatabaseEnricher: {ResourceId} edition={Edition} → purchasingModel={Model}",
            context.ArmResourceId, edition ?? "(null)", purchasingModel);
        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, purchasingModel, logger, cancellationToken);

        return new CoreSqlDatabaseResource
        {
            Id                          = b.Id,
            SubscriptionId              = b.SubscriptionId,
            SubscriptionName            = b.SubscriptionName,
            ResourceGroup               = b.ResourceGroup,
            ResourceGroupId             = b.ResourceGroupId,
            Name                        = b.Name,
            ArmResourceType             = b.ArmResourceType,
            ResourceTypeFriendly        = b.ResourceTypeFriendly,
            Location                    = b.Location,
            ArmResourceId               = b.ArmResourceId,
            CollectedTags               = b.Tags,
            ServerName                  = serverName,
            Edition                     = edition,
            ServiceObjective            = serviceObjective,
            MaxSizeGb                   = maxSizeGb,
            PurchasingModel             = purchasingModel,
            SkuCapacity                 = skuCapacity,
            MinVCores                   = minVCores,
            AutoPauseDelayMinutes       = autoPauseDelayMinutes,
            LicenseType                 = licenseType,
            CpuPercentAvg               = scalars.CpuAvg,
            CpuPercentP95               = scalars.CpuP95,
            CpuPercentMax               = scalars.CpuMax,
            SqlInstanceCpuPercentAvg    = scalars.SqlInstanceCpuAvg,
            SqlInstanceCpuPercentP95    = scalars.SqlInstanceCpuP95,
            SqlInstanceCpuPercentMax    = scalars.SqlInstanceCpuMax,
            DataIoPercentAvg            = scalars.DataIoAvg,
            DataIoPercentP95            = scalars.DataIoP95,
            DataIoPercentMax            = scalars.DataIoMax,
            DtuPercentAvg               = scalars.DtuAvg,
            DtuPercentP95               = scalars.DtuP95,
            DtuPercentMax               = scalars.DtuMax,
            StoragePercent              = scalars.StoragePercent,
            ConnectionsSuccessful       = scalars.Connections,
            Deadlocks                   = scalars.Deadlocks,
            MetricsCollectedAt          = collectedAt,
            MetricDataPoints            = dataPoints,
        };
    }

    private static async Task<(SqlDatabaseScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, string purchasingModel, ILogger logger, CancellationToken ct)
    {
        var empty = new SqlDatabaseScalars(null, null, null, null, null, null, null, null, null, null, null, null, null, null, null);
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (empty, [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            // Common metrics collected for all purchasing models.
            var metricNames = new List<string> { "storage_percent", "connection_successful", "deadlock" };

            if (purchasingModel == "DTU")
            {
                metricNames.Add("dtu_consumption_percent");
            }
            else
            {
                metricNames.Add("cpu_percent");
                metricNames.Add("sql_instance_cpu_percent");
                metricNames.Add("physical_data_read_percent");
            }

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                metricNames,
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Average, MetricAggregationType.Maximum, MetricAggregationType.Minimum, MetricAggregationType.Total }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricStoragePercent,
                metrics, "storage_percent",
                avg: v => v.Average);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricConnectionsSuccessful,
                metrics, "connection_successful",
                total: v => v.Total);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricDeadlocks,
                metrics, "deadlock",
                total: v => v.Total);

            double? cpuAvg = null, cpuP95 = null, cpuMax = null;
            double? sqlInstanceCpuAvg = null, sqlInstanceCpuP95 = null, sqlInstanceCpuMax = null;
            double? dataIoAvg = null, dataIoP95 = null, dataIoMax = null;
            double? dtuAvg = null, dtuP95 = null, dtuMax = null;

            if (purchasingModel == "DTU")
            {
                AddDataPoints(dataPoints, context.ArmResourceId, MetricDtuPercent,
                    metrics, "dtu_consumption_percent",
                    avg: v => v.Average, max: v => v.Maximum);

                dtuAvg = MetricSeriesAggregates.PeriodAverage(metrics, "dtu_consumption_percent");
                dtuP95 = MetricSeriesAggregates.PeriodP95(metrics, "dtu_consumption_percent");
                dtuMax = MetricSeriesAggregates.PeriodMax(metrics, "dtu_consumption_percent");
            }
            else
            {
                AddDataPoints(dataPoints, context.ArmResourceId, MetricCpuPercent,
                    metrics, "cpu_percent",
                    avg: v => v.Average, max: v => v.Maximum);

                AddDataPoints(dataPoints, context.ArmResourceId, MetricSqlInstanceCpuPercent,
                    metrics, "sql_instance_cpu_percent",
                    avg: v => v.Average, max: v => v.Maximum);

                AddDataPoints(dataPoints, context.ArmResourceId, MetricDataIoPercent,
                    metrics, "physical_data_read_percent",
                    avg: v => v.Average, max: v => v.Maximum);

                cpuAvg = MetricSeriesAggregates.PeriodAverage(metrics, "cpu_percent");
                cpuP95 = MetricSeriesAggregates.PeriodP95(metrics, "cpu_percent");
                cpuMax = MetricSeriesAggregates.PeriodMax(metrics, "cpu_percent");
                sqlInstanceCpuAvg = MetricSeriesAggregates.PeriodAverage(metrics, "sql_instance_cpu_percent");
                sqlInstanceCpuP95 = MetricSeriesAggregates.PeriodP95(metrics, "sql_instance_cpu_percent");
                sqlInstanceCpuMax = MetricSeriesAggregates.PeriodMax(metrics, "sql_instance_cpu_percent");
                dataIoAvg = MetricSeriesAggregates.PeriodAverage(metrics, "physical_data_read_percent");
                dataIoP95 = MetricSeriesAggregates.PeriodP95(metrics, "physical_data_read_percent");
                dataIoMax = MetricSeriesAggregates.PeriodMax(metrics, "physical_data_read_percent");
            }

            var scalars = new SqlDatabaseScalars(
                CpuAvg            : cpuAvg,
                CpuP95            : cpuP95,
                CpuMax            : cpuMax,
                SqlInstanceCpuAvg : sqlInstanceCpuAvg,
                SqlInstanceCpuP95 : sqlInstanceCpuP95,
                SqlInstanceCpuMax : sqlInstanceCpuMax,
                DataIoAvg         : dataIoAvg,
                DataIoP95         : dataIoP95,
                DataIoMax         : dataIoMax,
                DtuAvg            : dtuAvg,
                DtuP95            : dtuP95,
                DtuMax            : dtuMax,
                StoragePercent    : MetricSeriesAggregates.PeriodAverage(metrics, "storage_percent"),
                Connections       : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "connection_successful"),
                Deadlocks         : (long?)MetricSeriesAggregates.PeriodTotal(metrics, "deadlock"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "SqlDatabaseEnricher: metrics query failed for {ResourceId} (purchasingModel={Model})",
                context.ArmResourceId, purchasingModel);
            return (empty, [], null);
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

    private static string? ParseServerName(string normalisedArmId)
    {
        var parts = normalisedArmId.Split('/');
        var idx   = Array.FindIndex(parts, p => p.Equals("servers", StringComparison.OrdinalIgnoreCase));
        return idx >= 0 && idx + 1 < parts.Length ? parts[idx + 1] : null;
    }

    private record SqlDatabaseScalars(
        double? CpuAvg, double? CpuP95, double? CpuMax,
        double? SqlInstanceCpuAvg, double? SqlInstanceCpuP95, double? SqlInstanceCpuMax,
        double? DataIoAvg, double? DataIoP95, double? DataIoMax,
        double? DtuAvg, double? DtuP95, double? DtuMax,
        double? StoragePercent,
        long? Connections, long? Deadlocks);
}
