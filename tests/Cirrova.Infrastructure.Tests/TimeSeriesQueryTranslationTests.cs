using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Data.Configurations;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Tests;

/// <summary>
/// Checks the time-series mappings and the LINQ shapes the metric and log repositories use.
/// No database is needed: <c>ToQueryString</c> only compiles the query.
/// </summary>
public class TimeSeriesQueryTranslationTests
{
    private static CirrovaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CirrovaDbContext>()
            .UseNpgsql("Host=localhost;Database=cirrova;Username=cirrova;Password=cirrova")
            .Options);

    [Fact]
    public void Hypertable_keys_include_the_time_column()
    {
        using var db = CreateContext();

        var metricKey = db.Model.FindEntityType(typeof(ResourceMetricDataPoint))!.FindPrimaryKey()!;
        Assert.Equal(["ResourceArmId", "MetricName", "PeriodStart"], metricKey.Properties.Select(p => p.Name));

        var logKey = db.Model.FindEntityType(typeof(ApplicationLogEntry))!.FindPrimaryKey()!;
        Assert.Contains(logKey.Properties, p => p.Name == nameof(ApplicationLogEntry.Timestamp));
    }

    [Fact]
    public void Metric_series_for_resources_uses_any()
    {
        using var db = CreateContext();
        string[] ids = ["/subscriptions/a/x", "/subscriptions/a/y"];
        var from = DateTime.UtcNow.AddDays(-7);

        var sql = db.ResourceMetricDataPoints
            .Where(p => ids.Contains(p.ResourceArmId) && p.MetricName == "cpu_percent" && p.PeriodStart >= from)
            .ToQueryString();

        Assert.Contains($"\"{ResourceMetricDataPointConfiguration.TableName}\"", sql);
        Assert.Contains("ANY", sql);
    }

    [Fact]
    public void Log_query_filters_and_orders_newest_first()
    {
        using var db = CreateContext();
        var from = DateTime.UtcNow.AddDays(-1);
        var pattern = "%sign%";

        var sql = db.ApplicationLogs
            .Where(l => l.Timestamp >= from && l.OrganisationId == null && EF.Functions.ILike(l.RenderedMessage, pattern))
            .OrderByDescending(l => l.Timestamp)
            .Take(100)
            .ToQueryString();

        Assert.Contains("ILIKE", sql);
        Assert.Contains("\"OrganisationId\" IS NULL", sql);
        Assert.Contains("ORDER BY a.\"Timestamp\" DESC", sql);
    }

    [Fact]
    public void Log_properties_column_is_jsonb()
    {
        using var db = CreateContext();
        var entity = db.Model.FindEntityType(typeof(ApplicationLogEntry))!;

        Assert.Equal("jsonb", entity.FindProperty(nameof(ApplicationLogEntry.Properties))!.GetColumnType());
    }
}
