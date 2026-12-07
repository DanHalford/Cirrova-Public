using System.Text.Json;
using Cirrova.Infrastructure.Data.Configurations;
using Npgsql;
using NpgsqlTypes;
using Serilog.Events;
using Serilog.Sinks.PeriodicBatching;

namespace Cirrova.Infrastructure.Logging;

/// <summary>
/// Serilog batching sink that writes log events to the <c>ApplicationLogs</c> table with binary
/// COPY. Well-known audit properties get their own columns; the rest go to a JSON column.
/// </summary>
/// <remarks>
/// Uses its own <see cref="NpgsqlDataSource"/> with no logger attached, not EF Core: EF logs its
/// commands, and logging the sink's own writes would feed back into the sink.
/// </remarks>
public sealed class PostgresLogSink(string connectionString) : IBatchedLogEventSink, IDisposable, IAsyncDisposable
{
    private static readonly HashSet<string> ReservedKeys =
        new(StringComparer.Ordinal) { "OrganisationId", "UserId", "EventType", "IpAddress", "UserAgent" };

    private readonly NpgsqlDataSource _dataSource = NpgsqlDataSource.Create(connectionString);

    public async Task EmitBatchAsync(IEnumerable<LogEvent> batch)
    {
        var events = batch as IReadOnlyCollection<LogEvent> ?? batch.ToList();
        if (events.Count == 0) return;

        await using var connection = await _dataSource.OpenConnectionAsync();
        await using var importer = await connection.BeginBinaryImportAsync(
            $"""
            COPY "{ApplicationLogEntryConfiguration.TableName}"
                ("Timestamp", "Level", "MessageTemplate", "RenderedMessage", "Exception",
                 "OrganisationId", "UserId", "EventType", "IpAddress", "UserAgent", "Properties")
            FROM STDIN (FORMAT BINARY)
            """);

        foreach (var e in events)
        {
            await importer.StartRowAsync();
            await importer.WriteAsync(e.Timestamp.UtcDateTime, NpgsqlDbType.TimestampTz);
            await importer.WriteAsync(e.Level.ToString(), NpgsqlDbType.Varchar);
            await importer.WriteAsync(e.MessageTemplate.Text, NpgsqlDbType.Text);
            await importer.WriteAsync(e.RenderMessage(), NpgsqlDbType.Text);
            await WriteAsync(importer, e.Exception?.ToString(), NpgsqlDbType.Text);
            await WriteAsync(importer, ExtractGuid(e, "OrganisationId"));
            await WriteAsync(importer, ExtractGuid(e, "UserId"));
            await WriteAsync(importer, Truncate(ExtractString(e, "EventType"), 100), NpgsqlDbType.Varchar);
            await WriteAsync(importer, Truncate(ExtractString(e, "IpAddress"), 45), NpgsqlDbType.Varchar);
            await WriteAsync(importer, Truncate(ExtractString(e, "UserAgent"), 1000), NpgsqlDbType.Varchar);
            await WriteAsync(importer, SerialiseRemaining(e), NpgsqlDbType.Jsonb);
        }

        await importer.CompleteAsync();
    }

    public Task OnEmptyBatchAsync() => Task.CompletedTask;

    public void Dispose() => _dataSource.Dispose();

    public ValueTask DisposeAsync() => _dataSource.DisposeAsync();

    private static Task WriteAsync(NpgsqlBinaryImporter importer, string? value, NpgsqlDbType type) =>
        value is null ? importer.WriteNullAsync() : importer.WriteAsync(value, type);

    private static Task WriteAsync(NpgsqlBinaryImporter importer, Guid? value) =>
        value is null ? importer.WriteNullAsync() : importer.WriteAsync(value.Value, NpgsqlDbType.Uuid);

    private static string? SerialiseRemaining(LogEvent e)
    {
        var remaining = new Dictionary<string, string?>();
        foreach (var (key, value) in e.Properties)
        {
            if (!ReservedKeys.Contains(key))
                remaining[key] = value is ScalarValue { Value: { } raw } ? raw.ToString() : value.ToString();
        }
        return remaining.Count > 0 ? JsonSerializer.Serialize(remaining) : null;
    }

    private static string? ExtractString(LogEvent e, string key)
    {
        if (!e.Properties.TryGetValue(key, out var v)) return null;
        return v is ScalarValue { Value: { } raw } ? raw.ToString() : v.ToString().Trim('"');
    }

    private static Guid? ExtractGuid(LogEvent e, string key) =>
        Guid.TryParse(ExtractString(e, key), out var id) ? id : null;

    private static string? Truncate(string? value, int max) =>
        value is null || value.Length <= max ? value : value[..max];
}
