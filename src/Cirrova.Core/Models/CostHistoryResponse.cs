namespace Cirrova.Core.Models;

/// <summary>
/// Wraps raw daily cost history with pre-computed statistics.
/// Returned by all cost-history endpoints so pages receive ready-to-display
/// figures rather than computing their own (potentially inconsistent) averages.
/// </summary>
public record CostHistoryResponse
{
    public IReadOnlyList<CostHistoryPoint> History { get; init; } = [];
    public CostStats Stats { get; init; } = new();
}

/// <summary>
/// Pre-computed cost statistics derived from <see cref="CostHistoryResponse.History"/>.
/// All averages treat calendar days with no billing data as $0.
/// </summary>
public record CostStats
{
    /// <summary>
    /// Average daily cost over the full returned history window.
    /// Denominator is calendar days from the first data point to today,
    /// so zero-cost days dilute the average correctly.
    /// </summary>
    public decimal AvgDailyLifetime { get; init; }

    /// <summary>
    /// Sum of costs over the last 7 calendar days divided by 7.
    /// Used as the daily rate for forecast projections.
    /// </summary>
    public decimal RollingSevenDayAvg { get; init; }

    /// <summary>Actual spend recorded in the current calendar month.</summary>
    public decimal CurrentMonthTotal { get; init; }

    /// <summary>Actual spend over the most recent 30 calendar days.</summary>
    public decimal Last30DayTotal { get; init; }

    /// <summary>
    /// Number of calendar days covered by <see cref="Last30DayTotal"/>.
    /// Less than 30 when the earliest history point falls within the last 30 days.
    /// </summary>
    public int Last30DayWindowDays { get; init; }

    /// <summary>
    /// Month-end projection: current month spend to date plus
    /// <see cref="RollingSevenDayAvg"/> multiplied by the remaining days in the month.
    /// </summary>
    public decimal ProjectedMonthEnd { get; init; }

    /// <summary>
    /// Lower bound of the month-end projection: point estimate minus one standard deviation
    /// of the remaining-day sum (stdDev × √remainingDays), clamped to current month spend.
    /// </summary>
    public decimal ProjectedMonthLow { get; init; }

    /// <summary>
    /// Upper bound of the month-end projection: point estimate plus one standard deviation
    /// of the remaining-day sum (stdDev × √remainingDays).
    /// </summary>
    public decimal ProjectedMonthHigh { get; init; }

    /// <summary>
    /// Standard deviation of daily costs across the rolling 7-day window (zeros filled for
    /// missing days). Used by charts to draw a per-day widening confidence band.
    /// </summary>
    public decimal DailyRateStdDev { get; init; }

    /// <summary>
    /// Qualitative forecast confidence: "None" (no cost data in window), "Low", "Medium",
    /// or "High". Derived from data density in the 7-day window and coefficient of variation.
    /// </summary>
    public string ForecastConfidence { get; init; } = "None";

    /// <summary>Billing currency (taken from the most recent data point).</summary>
    public string Currency { get; init; } = string.Empty;
}
