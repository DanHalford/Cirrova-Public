using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.TimeSeries;

/// <summary>
/// Sets up the time-series tables. When the TimescaleDB extension is available, the metric and
/// log tables become hypertables with compression and retention policies. Without it they stay
/// ordinary tables and <see cref="PurgeExpiredAsync"/> applies retention instead.
/// </summary>
/// <remarks>
/// TimescaleDB is optional, so none of this is in the EF migrations: the tables are created by
/// the migration as plain tables and converted here. Every step is idempotent, and policies are
/// replaced on each run so configuration changes take effect.
/// </remarks>
public static class TimescaleInitializer
{
    // Compression needs every primary-key column in segmentby or orderby.
    private sealed record Table(
        string Name, string TimeColumn, string? SegmentBy, string OrderBy, Func<TimeSeriesOptions, int> RetentionDays);

    private static readonly Table[] Tables =
    [
        new(ResourceMetricDataPointConfiguration.TableName, "PeriodStart",
            SegmentBy: "\"ResourceArmId\", \"MetricName\"", OrderBy: "\"PeriodStart\" DESC",
            o => o.MetricRetentionDays),
        new(ApplicationLogEntryConfiguration.TableName, "Timestamp",
            SegmentBy: null, OrderBy: "\"Timestamp\" DESC, \"Id\"",
            o => o.LogRetentionDays),
    ];

    /// <summary>
    /// Converts the tables to hypertables and applies policies. Returns whether TimescaleDB is
    /// managing the tables; false means plain PostgreSQL (or the tables do not exist yet).
    /// </summary>
    public static async Task<bool> InitialiseAsync(
        CirrovaDbContext db, TimeSeriesOptions options, ILogger logger, CancellationToken ct = default)
    {
        foreach (var table in Tables)
        {
            if (!await TableExistsAsync(db, table.Name, ct))
            {
                logger.LogWarning(
                    "Time-series table {Table} does not exist yet; apply the database migrations. Set-up will be retried",
                    table.Name);
                return false;
            }
        }

        if (!await TryEnableExtensionAsync(db, logger, ct))
            return false;

        foreach (var table in Tables)
        {
            var name = $"\"{table.Name}\"";

            // migrate_data moves existing rows into chunks if the table was used before TimescaleDB
            // was installed. Default indexes are skipped: the EF model already indexes the time column.
            await db.Database.ExecuteSqlAsync(
                $"""
                SELECT create_hypertable({name}::regclass, {table.TimeColumn}::name, chunk_time_interval => INTERVAL '7 days',
                    if_not_exists => TRUE, migrate_data => TRUE, create_default_indexes => FALSE)
                """, ct);

            await ApplyCompressionAsync(db, table, name, options.CompressAfterDays, ct);

            await db.Database.ExecuteSqlAsync($"SELECT remove_retention_policy({name}::regclass, if_exists => TRUE)", ct);
            var retention = table.RetentionDays(options);
            if (retention > 0)
                await db.Database.ExecuteSqlAsync(
                    $"SELECT add_retention_policy({name}::regclass, make_interval(days => {retention}))", ct);
        }

        logger.LogInformation(
            "TimescaleDB enabled for time-series tables (metrics kept {MetricDays} days, logs {LogDays} days, compression after {CompressDays} days; 0 = off)",
            options.MetricRetentionDays, options.LogRetentionDays, options.CompressAfterDays);
        return true;
    }

    /// <summary>
    /// Deletes rows older than the configured retention. Only needed without TimescaleDB, whose
    /// retention policies drop whole chunks instead.
    /// </summary>
    public static async Task<(int Metrics, int Logs)> PurgeExpiredAsync(
        CirrovaDbContext db, TimeSeriesOptions options, CancellationToken ct = default)
    {
        var metrics = 0;
        var logs = 0;
        var now = DateTime.UtcNow;

        if (options.MetricRetentionDays > 0)
        {
            var cutoff = now.AddDays(-options.MetricRetentionDays);
            metrics = await db.ResourceMetricDataPoints.Where(p => p.PeriodStart < cutoff).ExecuteDeleteAsync(ct);
        }

        if (options.LogRetentionDays > 0)
        {
            var cutoff = now.AddDays(-options.LogRetentionDays);
            logs = await db.ApplicationLogs.Where(l => l.Timestamp < cutoff).ExecuteDeleteAsync(ct);
        }

        return (metrics, logs);
    }

    private static async Task<bool> TryEnableExtensionAsync(CirrovaDbContext db, ILogger logger, CancellationToken ct)
    {
        var available = await db.Database
            .SqlQueryRaw<bool>("SELECT EXISTS (SELECT 1 FROM pg_available_extensions WHERE name = 'timescaledb') AS \"Value\"")
            .SingleAsync(ct);
        if (!available)
        {
            logger.LogInformation("TimescaleDB is not installed; time-series tables use plain PostgreSQL with daily retention");
            return false;
        }

        try
        {
            await db.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS timescaledb", ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Usually missing privileges, or timescaledb not in shared_preload_libraries.
            logger.LogWarning(ex,
                "TimescaleDB is installed but could not be enabled; time-series tables use plain PostgreSQL with daily retention");
            return false;
        }
    }

    private static async Task ApplyCompressionAsync(
        CirrovaDbContext db, Table table, string name, int compressAfterDays, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"SELECT remove_compression_policy({name}::regclass, if_exists => TRUE)", ct);
        if (compressAfterDays <= 0)
            return;

        // Compression settings cannot be changed once chunks are compressed, so set them only once.
        var enabled = await db.Database
            .SqlQueryRaw<bool>(
                "SELECT COALESCE((SELECT compression_enabled FROM timescaledb_information.hypertables " +
                "WHERE hypertable_schema = current_schema() AND hypertable_name = {0}), FALSE) AS \"Value\"",
                table.Name)
            .SingleAsync(ct);

        if (!enabled)
        {
            // ALTER TABLE takes no parameters. Every value here is a constant from the Tables list.
            var segmentBy = table.SegmentBy is null ? "" : $", timescaledb.compress_segmentby = '{table.SegmentBy}'";
            var sql = $"ALTER TABLE {name} SET (timescaledb.compress, " +
                      $"timescaledb.compress_orderby = '{table.OrderBy}'{segmentBy})";
            await db.Database.ExecuteSqlRawAsync(sql, ct);
        }

        await db.Database.ExecuteSqlAsync(
            $"SELECT add_compression_policy({name}::regclass, make_interval(days => {compressAfterDays}))", ct);
    }

    private static Task<bool> TableExistsAsync(CirrovaDbContext db, string tableName, CancellationToken ct) =>
        db.Database
            .SqlQueryRaw<bool>("SELECT to_regclass({0}) IS NOT NULL AS \"Value\"", $"\"{tableName}\"")
            .SingleAsync(ct);
}
