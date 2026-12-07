using Azure.Monitor.Query;
using Azure.Monitor.Query.Models;
using Azure.ResourceManager;
using Azure.ResourceManager.Storage;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Resources;
using AzStorageAccountResource = Azure.ResourceManager.Storage.StorageAccountResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.storage/storageaccounts</c> ARM resources with account kind, SKU,
/// access tier, and Azure Monitor capacity/transaction metrics.
/// </summary>
public sealed class StorageAccountEnricher : IResourceEnricher
{
    public const string MetricUsedCapacity = "used_capacity_bytes";
    public const string MetricTransactions  = "transactions";

    /// <inheritdoc />
    public string ArmResourceType => "microsoft.storage/storageaccounts";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var saResource = client.GetStorageAccountResource(
            AzStorageAccountResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var sa = await saResource.GetAsync(cancellationToken: cancellationToken);

        var (scalars, dataPoints, collectedAt) = await FetchMetricsAsync(context, cancellationToken);

        return new Cirrova.Core.Models.Resources.StorageAccountResource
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
            Kind             = sa.Value.Data.Kind?.ToString(),
            SkuName          = sa.Value.Data.Sku?.Name.ToString(),
            AccessTier       = sa.Value.Data.AccessTier?.ToString(),
            UsedCapacityBytesAvg = scalars.UsedCapacityAvg,
            TransactionsTotal    = scalars.TransactionsTotal,
            MetricsCollectedAt   = collectedAt,
            MetricDataPoints     = dataPoints,
        };
    }

    private static async Task<(StorageScalars Scalars, IReadOnlyList<ResourceMetricDataPoint> DataPoints, DateTime? CollectedAt)>
        FetchMetricsAsync(ResourceEnrichmentContext context, CancellationToken ct)
    {
        if (context.MetricsClient is not MetricsQueryClient metricsClient)
            return (new StorageScalars(null, null), [], null);

        try
        {
            var windowEnd   = DateTime.UtcNow;
            var windowStart = windowEnd - context.MetricsLookback;

            var response = await metricsClient.QueryResourceAsync(
                context.ArmResourceId,
                ["UsedCapacity", "Transactions"],
                new MetricsQueryOptions
                {
                    TimeRange    = new QueryTimeRange(windowStart, windowEnd),
                    Granularity  = context.MetricsGranularity,
                    Aggregations = { MetricAggregationType.Average, MetricAggregationType.Maximum, MetricAggregationType.Minimum, MetricAggregationType.Total }
                },
                ct);

            var metrics    = response.Value.Metrics;
            var dataPoints = new List<ResourceMetricDataPoint>();

            AddDataPoints(dataPoints, context.ArmResourceId, MetricUsedCapacity,
                metrics, "UsedCapacity", avg: v => v.Average);

            AddDataPoints(dataPoints, context.ArmResourceId, MetricTransactions,
                metrics, "Transactions", total: v => v.Total);

            var scalars = new StorageScalars(
                UsedCapacityAvg  : MetricSeriesAggregates.PeriodAverage(metrics, "UsedCapacity"),
                TransactionsTotal: MetricSeriesAggregates.PeriodTotal(metrics, "Transactions"));

            return (scalars, dataPoints, DateTime.UtcNow);
        }
        catch
        {
            return (new StorageScalars(null, null), [], null);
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

    private record StorageScalars(double? UsedCapacityAvg, double? TransactionsTotal);
}
