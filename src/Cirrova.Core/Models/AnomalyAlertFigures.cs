namespace Cirrova.Core.Models;

/// <summary>
/// Pre-formatted cost figures for a single anomaly notification, shared by every channel
/// (email, Teams, Slack and the org-level alert rules) so they all render the same,
/// mutually consistent numbers.
/// </summary>
/// <param name="BaselineAvg">Average daily cost across the baseline window, e.g. "0.95 AUD/day".</param>
/// <param name="RecentAvg">Average daily cost across the recent (anomalous) window — the figure
/// <paramref name="ChangeDescription"/> is calculated from.</param>
/// <param name="LastCompleteDay">Cost for the most recent complete day, with its date. Excludes
/// the current UTC day, whose Azure cost data is always partial.</param>
/// <param name="ChangeDescription">How far <paramref name="RecentAvg"/> sits above the baseline.</param>
/// <param name="ResourceUrl">Deep link to the resource in Cirrova.</param>
public sealed record AnomalyAlertFigures(
    string BaselineAvg,
    string RecentAvg,
    string LastCompleteDay,
    string ChangeDescription,
    string ResourceUrl);
