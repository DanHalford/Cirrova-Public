namespace Cirrova.Core.Enums;

public enum RunType
{
    /// <summary>
    /// Standard collection run. Fetches performance metrics over a rolling 24-hour window
    /// at 1-hour granularity.
    /// </summary>
    Standard,

    /// <summary>
    /// Deep-history collection run. Fetches performance metrics over a rolling 30-day window
    /// at 1-hour granularity, producing a longer time-series for trend analysis.
    /// </summary>
    DeepHistory
}
