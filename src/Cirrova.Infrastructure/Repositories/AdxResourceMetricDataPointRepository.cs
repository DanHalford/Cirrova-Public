using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Adx;
using Kusto.Data.Common;
using Kusto.Ingest;
using System.Text;
using System.Text.Json;

namespace Cirrova.Infrastructure.Repositories;

public class AdxResourceMetricDataPointRepository(
    ICslQueryProvider queryClient,
    IKustoIngestClient ingestClient,
    AdxOptions options) : IResourceMetricDataPointRepository
{
    private const string BaseTable = "ResourceMetricDataPointsMV";

    // ADX streaming ingestion limit is 4 MB per payload. Each JSON row is ~200–250 bytes,
    // so 2,000 rows ≈ 500 KB — well within the limit and safe for the streaming path.
    private const int StreamingChunkSize = 2000;

    public async Task BulkUpsertAsync(
        IEnumerable<ResourceMetricDataPoint> dataPoints,
        CancellationToken cancellationToken = default)
    {
        var props = new KustoIngestionProperties(options.Database, "ResourceMetricDataPoints")
        {
            Format = DataSourceFormat.multijson
        };

        var chunk = new List<ResourceMetricDataPoint>(StreamingChunkSize);
        foreach (var dp in dataPoints)
        {
            chunk.Add(dp);
            if (chunk.Count < StreamingChunkSize) continue;
            await IngestChunkAsync(chunk, props);
            chunk.Clear();
        }

        if (chunk.Count > 0)
            await IngestChunkAsync(chunk, props);
    }

    private async Task IngestChunkAsync(
        IReadOnlyList<ResourceMetricDataPoint> chunk,
        KustoIngestionProperties props)
    {
        var sb = new StringBuilder(chunk.Count * 220);
        foreach (var dp in chunk)
        {
            sb.AppendLine(JsonSerializer.Serialize(new
            {
                dp.ResourceArmId,
                dp.MetricName,
                PeriodStart = dp.PeriodStart.ToString("O"),
                PeriodEnd   = dp.PeriodEnd.ToString("O"),
                dp.Average,
                dp.Maximum,
                dp.Minimum,
                dp.Total
            }));
        }

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(sb.ToString()));
        await ingestClient.IngestFromStreamAsync(stream, props);
    }

    public async Task<IReadOnlyList<MetricSeriesPoint>> GetSeriesAsync(
        string armResourceId,
        string metricName,
        int maxDays = 30,
        CancellationToken cancellationToken = default)
    {
        var kql = $"""
            {BaseTable}
            | where ResourceArmId == '{armResourceId.Replace("'", "\\'")}'
                and MetricName == '{metricName.Replace("'", "\\'")}'
                and PeriodStart >= ago({maxDays}d)
            | order by PeriodStart asc
            | project PeriodStart, PeriodEnd, Average, Maximum, Total, Minimum
            """;

        using var reader = await queryClient.ExecuteQueryAsync(options.Database, kql, new ClientRequestProperties());
        var results = new List<MetricSeriesPoint>();
        while (reader.Read())
        {
            results.Add(new MetricSeriesPoint
            {
                PeriodStart = reader.GetDateTime(0),
                PeriodEnd = reader.GetDateTime(1),
                Average = reader.IsDBNull(2) ? null : reader.GetDouble(2),
                Maximum = reader.IsDBNull(3) ? null : reader.GetDouble(3),
                Total = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                Minimum = reader.IsDBNull(5) ? null : reader.GetDouble(5)
            });
        }
        return results;
    }

    public async Task<IReadOnlyList<string>> GetAvailableMetricsAsync(
        string armResourceId,
        CancellationToken cancellationToken = default)
    {
        var kql = $"""
            {BaseTable}
            | where ResourceArmId == '{armResourceId.Replace("'", "\\'")}'
            | distinct MetricName
            | order by MetricName asc
            """;

        using var reader = await queryClient.ExecuteQueryAsync(options.Database, kql, new ClientRequestProperties());
        var results = new List<string>();
        while (reader.Read())
            results.Add(reader.GetString(0));
        return results;
    }

    public async Task<long> CountAsync(CancellationToken cancellationToken = default)
    {
        var kql = $"{BaseTable} | count";
        using var reader = await queryClient.ExecuteQueryAsync(options.Database, kql, new ClientRequestProperties());
        return reader.Read() ? reader.GetInt64(0) : 0;
    }

    public async Task<IReadOnlyList<ResourceMetricDataPoint>> GetSeriesForResourcesAsync(
        IEnumerable<string> armResourceIds,
        string metricName,
        DateTime from,
        CancellationToken cancellationToken = default)
    {
        var idList = string.Join(", ", armResourceIds.Select(id => $"'{id.Replace("'", "\\'")}'"));
        if (string.IsNullOrEmpty(idList)) return [];

        var kql = $"""
            {BaseTable}
            | where ResourceArmId in ({idList})
                and MetricName == '{metricName.Replace("'", "\\'")}'
                and PeriodStart >= datetime({from:O})
            | project ResourceArmId, MetricName, PeriodStart, PeriodEnd, Average, Maximum, Minimum, Total
            """;

        using var reader = await queryClient.ExecuteQueryAsync(options.Database, kql, new ClientRequestProperties());
        var results = new List<ResourceMetricDataPoint>();
        while (reader.Read())
        {
            results.Add(new ResourceMetricDataPoint
            {
                ResourceArmId = reader.GetString(0),
                MetricName    = reader.GetString(1),
                PeriodStart   = reader.GetDateTime(2),
                PeriodEnd     = reader.GetDateTime(3),
                Average       = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                Maximum       = reader.IsDBNull(5) ? null : reader.GetDouble(5),
                Minimum       = reader.IsDBNull(6) ? null : reader.GetDouble(6),
                Total         = reader.IsDBNull(7) ? null : reader.GetDouble(7)
            });
        }
        return results;
    }
}
