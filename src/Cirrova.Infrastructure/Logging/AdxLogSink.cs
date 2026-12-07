using System.Text;
using System.Text.Json;
using Kusto.Data.Common;
using Kusto.Ingest;
using Serilog.Events;
using Serilog.Sinks.PeriodicBatching;

namespace Cirrova.Infrastructure.Logging;

/// <summary>
/// Serilog batching sink that ingests log events into the ADX ApplicationLogs table
/// using the application's shared <see cref="IKustoIngestClient"/>.
/// </summary>
public sealed class AdxLogSink(IKustoIngestClient ingestClient, string database) : IBatchedLogEventSink
{
    private const string TableName = "ApplicationLogs";

    // Well-known property keys extracted into dedicated ADX columns.
    private static readonly HashSet<string> ReservedKeys =
        new(StringComparer.Ordinal) { "OrganisationId", "UserId", "EventType", "IpAddress", "UserAgent" };

    public async Task EmitBatchAsync(IEnumerable<LogEvent> batch)
    {
        var entries = batch.Select(ToEntry).ToList();
        if (entries.Count == 0) return;

        var ndjson = string.Join('\n', entries.Select(e => JsonSerializer.Serialize(e)));
        var bytes  = Encoding.UTF8.GetBytes(ndjson);

        using var stream = new MemoryStream(bytes);
        var props = new KustoIngestionProperties(database, TableName)
        {
            Format = DataSourceFormat.multijson
        };

        await ingestClient.IngestFromStreamAsync(stream, props);
    }

    public Task OnEmptyBatchAsync() => Task.CompletedTask;

    private static AdxLogEntry ToEntry(LogEvent e)
    {
        var remaining = new Dictionary<string, string?>();

        foreach (var (key, value) in e.Properties)
        {
            if (!ReservedKeys.Contains(key))
                remaining[key] = ScalarString(value);
        }

        return new AdxLogEntry
        {
            Timestamp       = e.Timestamp.UtcDateTime,
            Level           = e.Level.ToString(),
            MessageTemplate = e.MessageTemplate.Text,
            RenderedMessage = e.RenderMessage(),
            Exception       = e.Exception?.ToString(),
            OrganisationId  = ExtractString(e, "OrganisationId"),
            UserId          = ExtractString(e, "UserId"),
            EventType       = ExtractString(e, "EventType"),
            IpAddress       = ExtractString(e, "IpAddress"),
            UserAgent       = ExtractString(e, "UserAgent"),
            Properties      = remaining.Count > 0 ? JsonSerializer.Serialize(remaining) : null
        };
    }

    private static string? ExtractString(LogEvent e, string key)
    {
        if (!e.Properties.TryGetValue(key, out var v)) return null;
        return v is ScalarValue { Value: { } raw } ? raw.ToString() : v.ToString().Trim('"');
    }

    private static string? ScalarString(LogEventPropertyValue v)
    {
        return v is ScalarValue { Value: { } raw } ? raw.ToString() : v.ToString();
    }
}
