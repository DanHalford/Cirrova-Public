namespace Cirrova.Api.Models.Requests;

/// <summary>
/// Partial update of the current user's own preferences. Every field is optional —
/// a null leaves the existing value untouched.
/// </summary>
/// <param name="TimeZoneId">
/// IANA time zone id (e.g. <c>Europe/London</c>). Pass an empty string to clear it and
/// fall back to UTC.
/// </param>
/// <param name="WeeklyDigestEnabled">Whether to receive the weekly Cirrova update email.</param>
public sealed record UpdatePreferencesRequest(
    string? TimeZoneId = null,
    bool? WeeklyDigestEnabled = null);
