using Cirrova.Core.Models;
using Cirrova.Infrastructure.Logging;
using Cirrova.Infrastructure.Repositories;
using Cirrova.Infrastructure.TimeSeries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog.Events;
using Serilog.Parsing;

namespace Cirrova.IntegrationTests;

[Collection(PostgresCollection.Name)]
public class TimeSeriesTests(PostgresFixture fixture)
{
    [IntegrationFact]
    public async Task Timescale_set_up_creates_hypertables_and_is_repeatable()
    {
        await using var db = fixture.CreateContext();
        var options = new TimeSeriesOptions();

        Assert.True(await TimescaleInitializer.InitialiseAsync(db, options, NullLogger.Instance));
        Assert.True(await TimescaleInitializer.InitialiseAsync(db, options, NullLogger.Instance));

        var hypertables = await db.Database
            .SqlQueryRaw<string>("SELECT hypertable_name AS \"Value\" FROM timescaledb_information.hypertables")
            .ToListAsync();
        Assert.Contains("ResourceMetricDataPoints", hypertables);
        Assert.Contains("ApplicationLogs", hypertables);
    }

    [IntegrationFact]
    public async Task Metric_upsert_is_idempotent_and_keeps_the_latest_values()
    {
        var armId = $"/subscriptions/test/{Guid.NewGuid():N}";
        var start = DateTime.UtcNow.Date.AddHours(-3);

        ResourceMetricDataPoint Point(DateTime periodStart, double average) => new()
        {
            ResourceArmId = armId,
            MetricName    = "cpu_percent",
            PeriodStart   = periodStart,
            PeriodEnd     = periodStart.AddHours(1),
            Average       = average,
        };

        await using (var db = fixture.CreateContext())
        {
            var repo = new PgResourceMetricDataPointRepository(db);
            // The same key twice in one batch must not fail the merge.
            await repo.BulkUpsertAsync([Point(start, 10), Point(start, 11), Point(start.AddHours(1), 20)]);
            await repo.BulkUpsertAsync([Point(start, 50)]);
        }

        await using (var db = fixture.CreateContext())
        {
            var repo = new PgResourceMetricDataPointRepository(db);
            var series = await repo.GetSeriesAsync(armId, "cpu_percent", maxDays: 2);

            Assert.Equal(2, series.Count);
            Assert.Equal(50, series[0].Average);
            Assert.Equal(DateTimeKind.Utc, series[0].PeriodStart.Kind);
            Assert.Equal(["cpu_percent"], await repo.GetAvailableMetricsAsync(armId));

            var forResources = await repo.GetSeriesForResourcesAsync([armId], "cpu_percent", start.AddMinutes(-1));
            Assert.Equal(2, forResources.Count);
        }
    }

    [IntegrationFact]
    public async Task Log_sink_writes_entries_the_repository_can_find()
    {
        var orgId = Guid.NewGuid();
        var marker = Guid.NewGuid().ToString("N");
        var template = new MessageTemplateParser().Parse("Integration test {Marker}");

        var sink = new PostgresLogSink(fixture.ConnectionString);
        try
        {
            await sink.EmitBatchAsync(
            [
                new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Information, null, template,
                [
                    new LogEventProperty("Marker", new ScalarValue(marker)),
                    new LogEventProperty("OrganisationId", new ScalarValue(orgId.ToString())),
                    new LogEventProperty("EventType", new ScalarValue("IntegrationTest")),
                ]),
            ]);
        }
        finally
        {
            sink.Dispose();
        }

        await using var db = fixture.CreateContext();
        var entries = await new ApplicationLogRepository(db).QueryAsync(new ApplicationLogQuery
        {
            From           = DateTime.UtcNow.AddMinutes(-5),
            To             = DateTime.UtcNow.AddMinutes(5),
            OrganisationId = orgId,
            Search         = marker.ToUpperInvariant(), // ILIKE: case-insensitive
        });

        var entry = Assert.Single(entries);
        Assert.Equal("IntegrationTest", entry.EventType);
        Assert.Contains(marker, entry.RenderedMessage);
        Assert.Contains("Marker", entry.Properties);
    }
}
