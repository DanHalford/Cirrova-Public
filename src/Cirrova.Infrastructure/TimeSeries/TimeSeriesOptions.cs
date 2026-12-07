using Microsoft.Extensions.Configuration;

namespace Cirrova.Infrastructure.TimeSeries;

/// <summary>
/// Retention and compression for the time-series tables (<c>ResourceMetricDataPoints</c> and
/// <c>ApplicationLogs</c>), read from <c>Cirrova:TimeSeries</c>. A retention of 0 or less keeps
/// data indefinitely.
/// </summary>
public sealed class TimeSeriesOptions
{
    public const string SectionName = "Cirrova:TimeSeries";

    /// <summary>Days of hourly metrics to keep. Default 180.</summary>
    public int MetricRetentionDays { get; init; } = 180;

    /// <summary>Days of application and audit log to keep. Default 90.</summary>
    public int LogRetentionDays { get; init; } = 90;

    /// <summary>With TimescaleDB, compress chunks older than this many days. Default 7; 0 turns compression off.</summary>
    public int CompressAfterDays { get; init; } = 7;

    public static TimeSeriesOptions FromConfiguration(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<TimeSeriesOptions>() ?? new TimeSeriesOptions();
}
