using System.Globalization;
using System.Net;
using System.Text;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Notifications;

/// <summary>
/// Builds and sends the weekly "Your weekly Cirrova update" digest.
///
/// One email is produced per organisation membership, never one email spanning several
/// organisations: the content of each is restricted to the tenancies the recipient may
/// access inside that one organisation, using the same rule as
/// <c>TenancyAccessHelper.GetAllowedTenancyIdsAsync</c> — owners see every tenancy in
/// the organisation, everyone else sees only their explicitly granted tenancies.
/// </summary>
public sealed class WeeklyDigestService(
    IUserRepository userRepository,
    IOrganisationRepository orgRepository,
    IRecommendationRepository recommendationRepository,
    ICostAnomalyRepository anomalyRepository,
    IPlatformSettingsRepository platformSettingsRepository,
    IEmailService emailService,
    IConfiguration configuration,
    ILogger<WeeklyDigestService> logger) : IWeeklyDigestService
{
    private const string Subject = "Your weekly Cirrova update";

    /// <summary>How many items each section of the email lists before collapsing to a count.</summary>
    private const int MaxRowsPerSection = 8;

    /// <summary>
    /// How late a missed weekly boundary may still be sent. Beyond this the pass is skipped
    /// rather than mailing a "last week" summary days after the fact — which would otherwise
    /// happen after a long outage, or the first time an existing user is picked up.
    /// </summary>
    private static readonly TimeSpan CatchUpWindow = TimeSpan.FromHours(24);

    public async Task<int> RunPassAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
        {
            logger.LogDebug("No platform sender email configured; skipping weekly digest pass");
            return 0;
        }

        var subscribers = await userRepository.GetWeeklyDigestSubscribersAsync(ct);
        var sent = 0;

        foreach (var user in subscribers)
        {
            if (ct.IsCancellationRequested) break;

            var boundaryUtc = MostRecentBoundaryUtc(user.TimeZoneId, nowUtc);

            if (user.WeeklyDigestLastSentAt is { } lastSent && lastSent >= boundaryUtc)
                continue;

            if (nowUtc - boundaryUtc > CatchUpWindow)
            {
                // The boundary is too stale to mail, but record it so the user is not stuck
                // permanently behind and picks up cleanly at the next one.
                await userRepository.MarkWeeklyDigestSentAsync(user.Id, boundaryUtc, ct);
                continue;
            }

            try
            {
                sent += await SendForUserAsync(user, boundaryUtc, platformSettings, ct);
                await userRepository.MarkWeeklyDigestSentAsync(user.Id, boundaryUtc, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Weekly digest failed for user {UserId}", user.Id);
            }
        }

        if (sent > 0)
            logger.LogInformation("Weekly digest pass sent {Count} email(s)", sent);

        return sent;
    }

    public async Task<int> SendPreviewAsync(Guid userId, CancellationToken ct = default)
    {
        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
            return 0;

        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null) return 0;

        var boundaryUtc = MostRecentBoundaryUtc(user.TimeZoneId, DateTime.UtcNow);
        return await SendForUserAsync(user, boundaryUtc, platformSettings, ct);
    }

    // -------------------------------------------------------------------------
    // Per-user / per-organisation send
    // -------------------------------------------------------------------------

    private async Task<int> SendForUserAsync(
        User user, DateTime boundaryUtc, PlatformSettings platformSettings, CancellationToken ct)
    {
        var memberships = await orgRepository.GetMembershipsForUserAsync(user.Id, ct);
        var timeZone = ResolveTimeZone(user.TimeZoneId);
        var sent = 0;

        foreach (var membership in memberships)
        {
            if (ct.IsCancellationRequested) break;

            var org = membership.Organisation;
            if (org is null || !org.IsEnabled)
                continue;

            // Mirrors the in-app gate on the insight and anomaly endpoints: no data is
            // served, and none is mailed, while the licence is outside its active window.
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                continue;

            var allowedTenancyIds = await GetAllowedTenancyIdsAsync(user.Id, membership, ct);

            var digest = await BuildDigestAsync(allowedTenancyIds, boundaryUtc, ct);
            var body = RenderBody(user, org.Name, digest, boundaryUtc, timeZone);

            await emailService.SendAsync(
                fromAddress:       platformSettings.EmailSenderAddress!,
                fromDisplayName:   platformSettings.EmailSenderDisplayName ?? platformSettings.EmailSenderAddress!,
                toAddress:         user.Email,
                toDisplayName:     user.DisplayName,
                subject:           Subject,
                htmlBody:          body,
                cancellationToken: ct);

            sent++;
        }

        return sent;
    }

    /// <summary>
    /// Resolves the tenancies this user may see inside this one organisation. The
    /// organisation boundary is applied first in both branches: an owner's tenancy list is
    /// read from their own organisation, and a non-owner's memberships are filtered to it,
    /// so owning one organisation never widens the digest to another.
    /// </summary>
    private async Task<IReadOnlyList<Guid>> GetAllowedTenancyIdsAsync(
        Guid userId, OrganisationMembership membership, CancellationToken ct)
    {
        if (membership.IsOwner)
        {
            var orgTenancies = await orgRepository.GetTenanciesForOrgAsync(membership.OrganisationId, ct);
            return orgTenancies.Select(t => t.Id).ToList();
        }

        var tenancyMemberships = await orgRepository.GetTenancyMembershipsForUserAsync(
            userId, membership.OrganisationId, ct);
        return tenancyMemberships.Select(m => m.TenancyId).ToList();
    }

    // -------------------------------------------------------------------------
    // Content
    // -------------------------------------------------------------------------

    private sealed record DigestContent(
        IReadOnlyList<Recommendation> Insights,
        int OpenInsightCount,
        int NewInsightCount,
        decimal TotalMonthlySaving,
        string? SavingCurrency,
        IReadOnlyList<CostAnomaly> Anomalies,
        int ActiveAnomalyCount,
        int NewAnomalyCount)
    {
        public bool IsEmpty => OpenInsightCount == 0 && ActiveAnomalyCount == 0;
    }

    private async Task<DigestContent> BuildDigestAsync(
        IReadOnlyList<Guid> allowedTenancyIds, DateTime boundaryUtc, CancellationToken ct)
    {
        var weekStartUtc = boundaryUtc.AddDays(-7);

        // IncludeDismissed stays false, which is exactly the requested rule: anything
        // acknowledged, marked not-relevant or a false positive, implemented, or currently
        // snoozed is excluded. AllowedTenancyIds is never null here — a null would mean
        // "no tenancy restriction" and leak across organisations.
        var insightFilter = new RecommendationFilter(
            AllowedTenancyIds: allowedTenancyIds,
            SortBy: "estimatedMonthlySaving",
            SortDescending: true);

        var (insights, openInsightCount) =
            await recommendationRepository.GetFilteredAsync(insightFilter, 0, MaxRowsPerSection, ct);

        var (_, newInsightCount) = await recommendationRepository.GetFilteredAsync(
            insightFilter with { DetectedSince = weekStartUtc }, 0, 1, ct);

        var savingSummaries = await recommendationRepository.GetCategorySummariesAsync(insightFilter, ct);
        var totalSaving = savingSummaries.Sum(s => s.TotalEstimatedMonthlySaving);
        var savingCurrency = savingSummaries
            .Where(s => !string.IsNullOrWhiteSpace(s.Currency))
            .OrderByDescending(s => s.Count)
            .Select(s => s.Currency)
            .FirstOrDefault();

        // Anomalies: Active only, so acknowledged and auto-resolved ones are left out.
        var anomalyFilter = new CostAnomalyFilter(
            Status: AnomalyStatus.Active,
            AllowedTenancyIds: allowedTenancyIds);

        var (anomalies, activeAnomalyCount) =
            await anomalyRepository.GetFilteredAsync(anomalyFilter, 0, MaxRowsPerSection, ct);

        var (_, newAnomalyCount) = await anomalyRepository.GetFilteredAsync(
            anomalyFilter with { DetectedSince = weekStartUtc }, 0, 1, ct);

        return new DigestContent(
            insights, openInsightCount, newInsightCount, totalSaving, savingCurrency,
            anomalies, activeAnomalyCount, newAnomalyCount);
    }

    // -------------------------------------------------------------------------
    // Rendering
    // -------------------------------------------------------------------------

    private string RenderBody(
        User user, string orgName, DigestContent digest, DateTime boundaryUtc, TimeZoneInfo timeZone)
    {
        var appUrl = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;

        var localBoundary = TimeZoneInfo.ConvertTimeFromUtc(boundaryUtc, timeZone);
        var periodStart = localBoundary.AddDays(-7);
        var periodEnd = localBoundary.AddDays(-1);

        var tokens = new Dictionary<string, string>
        {
            ["RecipientName"]    = FirstName(user.DisplayName),
            ["OrganisationName"] = orgName,
            ["PeriodLabel"]      = FormatPeriod(periodStart, periodEnd),
            ["AppUrl"]           = appUrl,
        };

        var rawTokens = new Dictionary<string, string>
        {
            ["SummaryBlock"]   = digest.IsEmpty ? string.Empty : BuildSummaryBlock(digest),
            ["EmptyBlock"]     = digest.IsEmpty ? BuildEmptyBlock() : string.Empty,
            ["SavingBlock"]    = BuildSavingBlock(digest),
            ["InsightSection"] = BuildInsightSection(digest, appUrl),
            ["AnomalySection"] = BuildAnomalySection(digest, appUrl),
        };

        return EmailTemplateRenderer.Render("weekly-digest.html", tokens, rawTokens);
    }

    private static string BuildSummaryBlock(DigestContent digest) =>
        $"""
        <tr>
          <td style="padding:24px 32px 0;">
            <table cellpadding="0" cellspacing="0" width="100%" style="border-collapse:separate;border-spacing:0;">
              <tr>
                {StatCard("&#128161;", "#fef9ee", "Open insights", digest.OpenInsightCount, digest.NewInsightCount, "#1a2b45", "0 12px 0 0")}
                {StatCard("&#128200;", "#fef2f2", "Active anomalies", digest.ActiveAnomalyCount, digest.NewAnomalyCount, "#dc2626", "0")}
              </tr>
            </table>
          </td>
        </tr>
        """;

    private static string StatCard(
        string icon, string iconBg, string label, int total, int newCount, string valueColour, string outerPadding) =>
        $"""
        <td width="50%" style="padding:{outerPadding};vertical-align:top;">
          <table cellpadding="0" cellspacing="0" width="100%" style="background:#f9fafb;border:1px solid #e5e7eb;border-radius:10px;">
            <tr>
              <td style="padding:18px 20px;">
                <table cellpadding="0" cellspacing="0" width="100%">
                  <tr>
                    <td style="width:52px;vertical-align:top;padding-right:12px;">
                      <table cellpadding="0" cellspacing="0"><tr><td style="width:40px;height:40px;background:{iconBg};border-radius:50%;text-align:center;vertical-align:middle;font-size:19px;line-height:40px;">{icon}</td></tr></table>
                    </td>
                    <td style="vertical-align:top;">
                      <div style="font-size:11px;color:#9ca3af;text-transform:uppercase;letter-spacing:0.06em;margin-bottom:3px;">{WebUtility.HtmlEncode(label)}</div>
                      <div style="font-size:26px;font-weight:700;color:{valueColour};line-height:1.1;">{total.ToString("N0", CultureInfo.InvariantCulture)}</div>
                      <div style="font-size:12px;color:#6b7280;margin-top:3px;">{newCount.ToString("N0", CultureInfo.InvariantCulture)} new this week</div>
                    </td>
                  </tr>
                </table>
              </td>
            </tr>
          </table>
        </td>
        """;

    private static string BuildSavingBlock(DigestContent digest)
    {
        if (digest.IsEmpty || digest.TotalMonthlySaving <= 0)
            return string.Empty;

        var amount = WebUtility.HtmlEncode(FormatMoney(digest.TotalMonthlySaving, digest.SavingCurrency));

        return $"""
        <tr>
          <td style="padding:16px 32px 0;">
            <div style="background:#f0fdf4;border:1px solid #bbf7d0;border-radius:8px;padding:14px 20px;font-size:14px;color:#166534;line-height:1.5;">
              Acting on the open insights could save an estimated <strong>{amount}</strong> per month.
            </div>
          </td>
        </tr>
        """;
    }

    private static string BuildEmptyBlock() =>
        """
        <tr>
          <td style="padding:24px 32px 0;">
            <div style="background:#f0fdf4;border:1px solid #bbf7d0;border-radius:10px;padding:28px 24px;text-align:center;">
              <div style="font-size:34px;line-height:1;margin-bottom:10px;">&#127881;</div>
              <div style="font-size:17px;font-weight:700;color:#166534;margin-bottom:6px;">Nothing needs your attention</div>
              <div style="font-size:14px;color:#15803d;line-height:1.5;">No new anomalies or insights have been recorded last week, and nothing is left open from before.</div>
            </div>
          </td>
        </tr>
        """;

    private static string BuildInsightSection(DigestContent digest, string appUrl)
    {
        if (digest.Insights.Count == 0) return string.Empty;

        var rows = new StringBuilder();
        for (var i = 0; i < digest.Insights.Count; i++)
        {
            var insight = digest.Insights[i];
            var subtitle = $"{CategoryLabel(insight.Category)} • {insight.SubscriptionName}";
            var saving = insight.EstimatedMonthlySaving is > 0
                ? FormatMoney(insight.EstimatedMonthlySaving.Value, insight.Currency)
                : "—";

            rows.Append(ItemRow(
                insight.ResourceName,
                subtitle,
                saving,
                "#16a34a",
                insight.Severity.ToString(),
                i == digest.Insights.Count - 1));
        }

        return Section(
            "Top open insights",
            rows.ToString(),
            digest.OpenInsightCount - digest.Insights.Count,
            appUrl,
            "/insights");
    }

    private static string BuildAnomalySection(DigestContent digest, string appUrl)
    {
        if (digest.Anomalies.Count == 0) return string.Empty;

        var rows = new StringBuilder();
        for (var i = 0; i < digest.Anomalies.Count; i++)
        {
            var anomaly = digest.Anomalies[i];
            var subtitle = $"{anomaly.SubscriptionName} • since {FormatDate(anomaly.AnomalyStartDate)}";
            var delta = anomaly.AnomalyDailyAverage - anomaly.BaselineDailyAverage;
            var value = $"+{FormatMoney(delta, anomaly.Currency)}/day";

            rows.Append(ItemRow(
                anomaly.ResourceName,
                subtitle,
                value,
                SeverityColour(anomaly.Severity),
                anomaly.Severity.ToString(),
                i == digest.Anomalies.Count - 1));
        }

        return Section(
            "Active cost anomalies",
            rows.ToString(),
            digest.ActiveAnomalyCount - digest.Anomalies.Count,
            appUrl,
            "/anomalies");
    }

    private static string Section(string heading, string rows, int remaining, string appUrl, string path)
    {
        var more = string.Empty;
        if (remaining > 0)
        {
            var text = $"and {remaining.ToString("N0", CultureInfo.InvariantCulture)} more";
            more = string.IsNullOrEmpty(appUrl)
                ? $"""<div style="font-size:13px;color:#6b7280;padding-top:10px;">{text}</div>"""
                : $"""<div style="font-size:13px;color:#6b7280;padding-top:10px;">{text} &mdash; <a href="{WebUtility.HtmlEncode(appUrl + path)}" style="color:#1a2b45;font-weight:600;">see them all</a></div>""";
        }

        return $"""
        <tr>
          <td style="padding:24px 32px 0;">
            <div style="font-size:12px;font-weight:700;text-transform:uppercase;letter-spacing:0.06em;color:#6b7280;margin-bottom:10px;">{WebUtility.HtmlEncode(heading)}</div>
            <table cellpadding="0" cellspacing="0" width="100%" style="border:1px solid #e5e7eb;border-radius:10px;border-collapse:separate;border-spacing:0;overflow:hidden;">
              {rows}
            </table>
            {more}
          </td>
        </tr>
        """;
    }

    private static string ItemRow(
        string title, string subtitle, string value, string valueColour, string badge, bool isLast)
    {
        // No rule under the final row — it would sit across the table's rounded bottom edge.
        var rule = isLast ? string.Empty : "border-bottom:1px solid #e5e7eb;";

        return $"""
        <tr>
          <td style="padding:12px 16px;{rule}vertical-align:top;">
            <div style="font-size:14px;font-weight:700;color:#1a2b45;">{WebUtility.HtmlEncode(Truncate(title, 60))}</div>
            <div style="font-size:12px;color:#6b7280;margin-top:2px;">{WebUtility.HtmlEncode(Truncate(subtitle, 70))}</div>
          </td>
          <td style="padding:12px 16px;{rule}text-align:right;vertical-align:top;white-space:nowrap;">
            <div style="font-size:14px;font-weight:700;color:{valueColour};">{WebUtility.HtmlEncode(value)}</div>
            <div style="font-size:11px;color:#9ca3af;text-transform:uppercase;letter-spacing:0.04em;margin-top:2px;">{WebUtility.HtmlEncode(badge)}</div>
          </td>
        </tr>
        """;
    }

    // -------------------------------------------------------------------------
    // Formatting helpers
    // -------------------------------------------------------------------------

    private static string FormatMoney(decimal amount, string? currency) =>
        string.IsNullOrWhiteSpace(currency)
            ? amount.ToString("N2", CultureInfo.InvariantCulture)
            : $"{amount.ToString("N2", CultureInfo.InvariantCulture)} {currency}";

    /// <summary>
    /// House date format for this email, matching the budget and alert templates. Pinned to
    /// the invariant culture like <see cref="FormatMoney"/>: without an explicit culture a
    /// date renders in whatever the host happens to be set to, so the same email could read
    /// "14 Sep 2026" on one instance and "9/14/2026" on another.
    /// </summary>
    private const string DateFormat = "dd MMM yyyy";

    private static string FormatDate(DateOnly date) =>
        date.ToString(DateFormat, CultureInfo.InvariantCulture);

    /// <summary>
    /// Renders the covered week, collapsing whatever the two ends share — but never the
    /// start's year, which would misstate a week spanning New Year.
    /// </summary>
    private static string FormatPeriod(DateTime start, DateTime end)
    {
        var endText = end.ToString(DateFormat, CultureInfo.InvariantCulture);

        if (start.Year == end.Year && start.Month == end.Month)
            return $"{start.ToString("dd", CultureInfo.InvariantCulture)}–{endText}";

        if (start.Year == end.Year)
            return $"{start.ToString("dd MMM", CultureInfo.InvariantCulture)}–{endText}";

        return $"{start.ToString(DateFormat, CultureInfo.InvariantCulture)}–{endText}";
    }

    private static string FirstName(string displayName)
    {
        var trimmed = displayName.Trim();
        if (trimmed.Length == 0) return "there";
        var space = trimmed.IndexOf(' ');
        return space > 0 ? trimmed[..space] : trimmed;
    }

    private static string Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty
        : value.Length <= max ? value
        : value[..(max - 1)] + "…";

    private static string SeverityColour(AnomalySeverity severity) => severity switch
    {
        AnomalySeverity.High   => "#dc2626",
        AnomalySeverity.Medium => "#ea580c",
        _                      => "#6b7280",
    };

    /// <summary>Matches the category labels shown on the in-app insights page.</summary>
    private static string CategoryLabel(RecommendationCategory category) => category switch
    {
        RecommendationCategory.OrphanedResource            => "Orphaned resource",
        RecommendationCategory.StoppedVm                   => "Stopped VM",
        RecommendationCategory.OverProvisioned             => "Over-provisioned",
        RecommendationCategory.ScheduleOpportunity         => "Schedule opportunity",
        RecommendationCategory.ReservedInstanceOpportunity => "Reserved instance",
        RecommendationCategory.UnusedResource              => "Unused resource",
        RecommendationCategory.HybridBenefitOpportunity    => "Hybrid benefit",
        RecommendationCategory.ExpiredResource             => "Expired resource",
        _                                                  => category.ToString(),
    };

    // -------------------------------------------------------------------------
    // Scheduling
    // -------------------------------------------------------------------------

    /// <summary>
    /// Returns the most recent Monday 00:00 in the user's own time zone, expressed in UTC.
    /// </summary>
    internal static DateTime MostRecentBoundaryUtc(string? timeZoneId, DateTime nowUtc)
    {
        var tz = ResolveTimeZone(timeZoneId);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tz);

        var daysSinceMonday = ((int)localNow.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        var localBoundary = DateTime.SpecifyKind(
            localNow.Date.AddDays(-daysSinceMonday), DateTimeKind.Unspecified);

        // A handful of zones start daylight saving at midnight, so local Monday 00:00 can be
        // a time that never happened. Step forward to the first minute that did.
        var guard = 0;
        while (tz.IsInvalidTime(localBoundary) && guard++ < 180)
            localBoundary = localBoundary.AddMinutes(1);

        return TimeZoneInfo.ConvertTimeToUtc(localBoundary, tz);
    }

    /// <summary>
    /// Resolves an IANA (or Windows) time zone id, falling back to UTC when it is unset or
    /// unknown to this host.
    /// </summary>
    internal static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return TimeZoneInfo.Utc;

        try { return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}
