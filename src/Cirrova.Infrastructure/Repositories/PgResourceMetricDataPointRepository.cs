using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// Stores hourly metrics in <c>ResourceMetricDataPoints</c> (a TimescaleDB hypertable when the
/// extension is available). Writes stream through binary COPY into a staging table and are
/// merged with <c>INSERT … ON CONFLICT DO UPDATE</c>, so re-collecting a window is idempotent.
/// </summary>
public class PgResourceMetricDataPointRepository(CirrovaDbContext dbContext) : IResourceMetricDataPointRepository
{
    private const string Table = ResourceMetricDataPointConfiguration.TableName;

    /// <inheritdoc />
    public async Task BulkUpsertAsync(
        IEnumerable<ResourceMetricDataPoint> dataPoints,
        CancellationToken cancellationToken = default)
    {
        var points = dataPoints as IReadOnlyCollection<ResourceMetricDataPoint> ?? dataPoints.ToList();
        if (points.Count == 0) return;

        var strategy = dbContext.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async ct =>
        {
            await dbContext.Database.OpenConnectionAsync(ct);
            try
            {
                var connection = (NpgsqlConnection)dbContext.Database.GetDbConnection();
                await using var transaction = await connection.BeginTransactionAsync(ct);

                await using (var create = new NpgsqlCommand(
                    $"""
                    CREATE TEMP TABLE metric_stage (
                        "ResourceArmId" varchar(1000) NOT NULL,
                        "MetricName"    varchar(100)  NOT NULL,
                        "PeriodStart"   timestamptz   NOT NULL,
                        "PeriodEnd"     timestamptz   NOT NULL,
                        "Average"       double precision,
                        "Maximum"       double precision,
                        "Minimum"       double precision,
                        "Total"         double precision
                    ) ON COMMIT DROP
                    """, connection, transaction))
                {
                    await create.ExecuteNonQueryAsync(ct);
                }

                await using (var importer = await connection.BeginBinaryImportAsync(
                    """COPY metric_stage ("ResourceArmId", "MetricName", "PeriodStart", "PeriodEnd", "Average", "Maximum", "Minimum", "Total") FROM STDIN (FORMAT BINARY)""",
                    ct))
                {
                    foreach (var p in points)
                    {
                        await importer.StartRowAsync(ct);
                        await importer.WriteAsync(p.ResourceArmId, NpgsqlDbType.Varchar, ct);
                        await importer.WriteAsync(p.MetricName, NpgsqlDbType.Varchar, ct);
                        await importer.WriteAsync(UtcDateTimeConverter.ToUtc(p.PeriodStart), NpgsqlDbType.TimestampTz, ct);
                        await importer.WriteAsync(UtcDateTimeConverter.ToUtc(p.PeriodEnd), NpgsqlDbType.TimestampTz, ct);
                        await WriteNullableAsync(importer, p.Average, ct);
                        await WriteNullableAsync(importer, p.Maximum, ct);
                        await WriteNullableAsync(importer, p.Minimum, ct);
                        await WriteNullableAsync(importer, p.Total, ct);
                    }
                    await importer.CompleteAsync(ct);
                }

                // DISTINCT ON keeps one row per key: ON CONFLICT cannot touch the same row twice.
                await using (var merge = new NpgsqlCommand(
                    $"""
                    INSERT INTO "{Table}" ("ResourceArmId", "MetricName", "PeriodStart", "PeriodEnd", "Average", "Maximum", "Minimum", "Total")
                    SELECT DISTINCT ON ("ResourceArmId", "MetricName", "PeriodStart")
                           "ResourceArmId", "MetricName", "PeriodStart", "PeriodEnd", "Average", "Maximum", "Minimum", "Total"
                    FROM metric_stage
                    ORDER BY "ResourceArmId", "MetricName", "PeriodStart"
                    ON CONFLICT ("ResourceArmId", "MetricName", "PeriodStart") DO UPDATE SET
                        "PeriodEnd" = EXCLUDED."PeriodEnd",
                        "Average"   = EXCLUDED."Average",
                        "Maximum"   = EXCLUDED."Maximum",
                        "Minimum"   = EXCLUDED."Minimum",
                        "Total"     = EXCLUDED."Total"
                    """, connection, transaction))
                {
                    merge.CommandTimeout = 300;
                    await merge.ExecuteNonQueryAsync(ct);
                }

                await transaction.CommitAsync(ct);
            }
            finally
            {
                await dbContext.Database.CloseConnectionAsync();
            }
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<MetricSeriesPoint>> GetSeriesAsync(
        string armResourceId,
        string metricName,
        int maxDays = 30,
        CancellationToken cancellationToken = default)
    {
        var from = DateTime.UtcNow.AddDays(-maxDays);
        return await dbContext.ResourceMetricDataPoints.AsNoTracking()
            .Where(p => p.ResourceArmId == armResourceId && p.MetricName == metricName && p.PeriodStart >= from)
            .OrderBy(p => p.PeriodStart)
            .Select(p => new MetricSeriesPoint
            {
                PeriodStart = p.PeriodStart,
                PeriodEnd   = p.PeriodEnd,
                Average     = p.Average,
                Maximum     = p.Maximum,
                Total       = p.Total,
                Minimum     = p.Minimum
            })
            .ToListAsync(cancellationToken);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetAvailableMetricsAsync(
        string armResourceId,
        CancellationToken cancellationToken = default) =>
        await dbContext.ResourceMetricDataPoints.AsNoTracking()
            .Where(p => p.ResourceArmId == armResourceId)
            .Select(p => p.MetricName)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(cancellationToken);

    /// <inheritdoc />
    public Task<long> CountAsync(CancellationToken cancellationToken = default) =>
        dbContext.ResourceMetricDataPoints.LongCountAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResourceMetricDataPoint>> GetSeriesForResourcesAsync(
        IEnumerable<string> armResourceIds,
        string metricName,
        DateTime from,
        CancellationToken cancellationToken = default)
    {
        var ids = armResourceIds.Distinct().ToArray();
        if (ids.Length == 0) return [];

        return await dbContext.ResourceMetricDataPoints.AsNoTracking()
            .Where(p => ids.Contains(p.ResourceArmId) && p.MetricName == metricName && p.PeriodStart >= from)
            .ToListAsync(cancellationToken);
    }

    private static Task WriteNullableAsync(NpgsqlBinaryImporter importer, double? value, CancellationToken ct) =>
        value.HasValue
            ? importer.WriteAsync(value.Value, NpgsqlDbType.Double, ct)
            : importer.WriteNullAsync(ct);
}
