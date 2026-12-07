using Cirrova.Core.Models;

namespace Cirrova.Core.Helpers;

/// <summary>
/// Computes <see cref="CostStats"/> from a list of daily cost history points.
/// Single source of truth for all cost statistics across the application.
/// </summary>
public static class CostStatsCalculator
{
    private const decimal DaysPerMonth = 365.25m / 12m;

    public static CostHistoryResponse BuildResponse(IReadOnlyList<CostHistoryPoint> history)
        => new() { History = history, Stats = Compute(history) };

    public static CostStats Compute(IReadOnlyList<CostHistoryPoint> history)
    {
        if (history.Count == 0)
            return new CostStats();

        var today    = DateOnly.FromDateTime(DateTime.UtcNow);
        var currency = history[^1].Currency;

        // ── Lifetime average ──────────────────────────────────────────────
        // Denominator is calendar days from the first data point to today,
        // treating days with no record as $0.
        var totalCost       = history.Sum(h => h.Cost);
        var firstDate       = history.Min(h => h.Date);
        var calendarDays    = Math.Max(1, today.DayNumber - firstDate.DayNumber + 1);
        var avgDailyLifetime = totalCost / calendarDays;

        // ── Rolling 7-day average, variance and confidence ───────────────
        var sevenDaysAgo = today.AddDays(-6);

        // Build the 7-day cost array filling any missing days with $0
        var last7 = Enumerable.Range(0, 7)
            .Select(i => today.AddDays(i - 6))
            .Select(d => history.FirstOrDefault(h => h.Date == d)?.Cost ?? 0m)
            .ToArray();

        var rollingSevenDayAvg = last7.Sum() / 7m;

        // Sample standard deviation of the 7-day window (divisor n−1 = 6)
        var mean7          = rollingSevenDayAvg;
        var sampleVariance = last7.Sum(c => (c - mean7) * (c - mean7)) / 6m;
        var dailyRateStdDev = (decimal)Math.Sqrt((double)sampleVariance);

        // Days with actual billing records in the window (for density scoring)
        var daysWithData = history.Count(h => h.Date >= sevenDaysAgo && h.Date <= today);

        // ── Current month ─────────────────────────────────────────────────
        var firstOfMonth      = new DateOnly(today.Year, today.Month, 1);
        var currentMonthTotal = history
            .Where(h => h.Date >= firstOfMonth)
            .Sum(h => h.Cost);

        // ── Last 30-day actual ────────────────────────────────────────────
        var thirtyDaysAgo       = today.AddDays(-29);
        var last30DayTotal      = history.Where(h => h.Date >= thirtyDaysAgo).Sum(h => h.Cost);
        var last30StartDate     = firstDate > thirtyDaysAgo ? firstDate : thirtyDaysAgo;
        var last30DayWindowDays = today.DayNumber - last30StartDate.DayNumber + 1;

        // ── Month-end projection with prediction interval ─────────────────
        var daysInMonth   = DateTime.DaysInMonth(today.Year, today.Month);
        var remainingDays = daysInMonth - today.Day;          // days after today
        var projectedMonthEnd = currentMonthTotal + rollingSevenDayAvg * remainingDays;

        // Uncertainty of the N-day sum scales as √N × dailyStdDev
        var projectionStdDev = remainingDays > 0
            ? dailyRateStdDev * (decimal)Math.Sqrt(remainingDays)
            : 0m;
        var projectedMonthLow  = Math.Max(currentMonthTotal, projectedMonthEnd - projectionStdDev);
        var projectedMonthHigh = projectedMonthEnd + projectionStdDev;

        // ── Forecast confidence ───────────────────────────────────────────
        // Combines data density (how many of 7 days had records) and
        // coefficient of variation (dailyStdDev / rollingAvg).
        string forecastConfidence;
        if (rollingSevenDayAvg == 0)
        {
            forecastConfidence = "None";
        }
        else
        {
            var cv           = dailyRateStdDev / rollingSevenDayAvg;
            var densityScore = daysWithData >= 6 ? 2 : daysWithData >= 3 ? 1 : 0;
            var cvScore      = cv < 0.5m ? 2 : cv <= 1.5m ? 1 : 0;
            forecastConfidence = Math.Min(densityScore, cvScore) switch
            {
                2 => "High",
                1 => "Medium",
                _ => "Low"
            };
        }

        return new CostStats
        {
            AvgDailyLifetime    = avgDailyLifetime,
            RollingSevenDayAvg  = rollingSevenDayAvg,
            CurrentMonthTotal   = currentMonthTotal,
            Last30DayTotal      = last30DayTotal,
            Last30DayWindowDays = last30DayWindowDays,
            ProjectedMonthEnd  = projectedMonthEnd,
            ProjectedMonthLow  = projectedMonthLow,
            ProjectedMonthHigh = projectedMonthHigh,
            DailyRateStdDev    = dailyRateStdDev,
            ForecastConfidence = forecastConfidence,
            Currency           = currency,
        };
    }
}
