using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Alerting;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Alerting;

/// <summary>
/// Checks budgets against configured alert thresholds after each collection run and
/// sends notification emails for any thresholds newly crossed in the current period.
/// </summary>
public class BudgetAlertService(
    IBudgetRepository budgetRepository,
    IUserRepository userRepository,
    IPlatformSettingsRepository platformSettingsRepository,
    CirrovaDbContext db,
    IWebhookService webhookService,
    IAlertDispatcher alertDispatcher,
    IEmailService? emailService,
    IConfiguration configuration,
    ILogger<BudgetAlertService> logger) : IBudgetAlertService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task CheckAndSendAlertsAsync(IReadOnlyList<string> subscriptionIds, CancellationToken ct = default)
    {
        if (emailService is null)
        {
            logger.LogDebug("Email service not configured; skipping budget alert checks");
            return;
        }

        // Derive the tenancy IDs from the collected subscriptions
        var tenancyIds = await db.AzureSubscriptions
            .Where(s => subscriptionIds.Contains(s.SubscriptionId))
            .Select(s => s.TenancyId)
            .Distinct()
            .ToListAsync(ct);

        // Load all tenancy-, subscription-, and resource-group-scoped budgets for these tenancies
        var tenancyBudgets = await budgetRepository.GetByTenancyIdsAsync(tenancyIds, ct);

        // Load tag collection budgets for the organisations those tenancies belong to
        var orgIds = await db.AzureTenancies
            .Where(t => tenancyIds.Contains(t.Id))
            .Select(t => t.OrganisationId)
            .Distinct()
            .ToListAsync(ct);

        var tagBudgets = new List<Budget>();
        foreach (var orgId in orgIds)
            tagBudgets.AddRange(await budgetRepository.GetTagCollectionBudgetsByOrganisationIdAsync(orgId, ct));

        var allBudgets = tenancyBudgets.Concat(tagBudgets).ToList();
        if (allBudgets.Count == 0) return;

        logger.LogInformation("Checking {Count} budget(s) for alert threshold crossings", allBudgets.Count);

        foreach (var budget in allBudgets)
        {
            try
            {
                await CheckBudgetAsync(budget, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Budget alert check failed for budget {BudgetId} (non-fatal)", budget.Id);
            }
        }
    }

    // -------------------------------------------------------------------------

    private async Task CheckBudgetAsync(Budget budget, CancellationToken ct)
    {
        var thresholds = DeserializeInts(budget.AlertThresholdsJson);
        var recipientIds = DeserializeGuids(budget.AlertRecipientUserIdsJson);

        if (thresholds.Count == 0 || recipientIds.Count == 0)
            return;

        var periodStart = GetCurrentPeriodStart(budget.Period);
        var spend = await CalculateSpendAsync(budget, periodStart, ct);

        if (budget.Amount <= 0) return;
        var percentUsed = (int)Math.Floor(spend / budget.Amount * 100m);

        var alreadyAlerted = budget.LastAlertedPeriodStart == periodStart
            ? budget.LastAlertedThreshold ?? 0
            : 0;

        var thresholdToAlert = thresholds
            .Where(t => t <= percentUsed && t > alreadyAlerted)
            .DefaultIfEmpty(0)
            .Max();

        if (thresholdToAlert == 0)
            return;

        logger.LogInformation(
            "Budget {BudgetId} ({Name}) has crossed the {Threshold}% threshold ({PercentUsed}% used); sending alerts",
            budget.Id, budget.Name ?? BudgetLabel(budget), thresholdToAlert, percentUsed);

        var budgetLabel = budget.Name ?? BudgetLabel(budget);
        var alertStateUpdated = false;

        // --- Email alerts ---
        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (!string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
        {
            var sentCount = 0;
            foreach (var userId in recipientIds)
            {
                try
                {
                    var user = await userRepository.GetByIdAsync(userId, ct);
                    if (user is null) continue;

                    var topContributors = await GetTopContributorsAsync(budget, periodStart, ct);
                    var alertTitle = percentUsed >= 100 ? "Budget exceeded" : $"Budget alert — {thresholdToAlert}% threshold";

                    var body = EmailTemplateRenderer.Render("budget-alert.html", new Dictionary<string, string>
                    {
                        ["RecipientName"]    = user.DisplayName,
                        ["BudgetName"]       = budgetLabel,
                        ["Threshold"]        = $"{thresholdToAlert}%",
                        ["PercentUsed"]      = $"{percentUsed}%",
                        ["CurrentSpend"]     = $"{spend:N2} {budget.Currency}",
                        ["BudgetAmount"]     = $"{budget.Amount:N2} {budget.Currency}",
                        ["Period"]           = budget.Period.ToString(),
                        ["PeriodStart"]      = periodStart.ToString("dd MMM yyyy"),
                        ["AlertTitle"]       = alertTitle,
                        ["PeriodLabel"]      = $"{budget.Period} • {periodStart:MMM yyyy}",
                        ["AppUrl"]           = configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty,
                        ["TopContributors"]  = topContributors,
                    });

                    var subject = percentUsed >= 100
                        ? $"Budget exceeded: {budgetLabel}"
                        : $"Budget alert ({thresholdToAlert}% threshold): {budgetLabel}";

                    await emailService!.SendAsync(
                        fromAddress:       platformSettings.EmailSenderAddress,
                        fromDisplayName:   platformSettings.EmailSenderDisplayName ?? platformSettings.EmailSenderAddress,
                        toAddress:         user.Email,
                        toDisplayName:     user.DisplayName,
                        subject:           subject,
                        htmlBody:          body,
                        cancellationToken: ct);

                    sentCount++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex,
                        "Failed to send budget alert to user {UserId} for budget {BudgetId}", userId, budget.Id);
                }
            }

            if (sentCount > 0) alertStateUpdated = true;
        }
        else
        {
            logger.LogDebug("No platform sender email configured; skipping budget email alerts for budget {BudgetId}", budget.Id);
        }

        // --- Webhook delivery ---
        if (budget.TenancyId.HasValue)
        {
            try
            {
                var orgId = await db.AzureTenancies
                    .Where(t => t.Id == budget.TenancyId.Value)
                    .Select(t => (Guid?)t.OrganisationId)
                    .FirstOrDefaultAsync(ct);

                var payload = new
                {
                    eventType  = "budgetBreached",
                    eventId    = Guid.NewGuid().ToString(),
                    occurredAt = DateTime.UtcNow.ToString("o"),
                    tenancyId  = budget.TenancyId.Value.ToString(),
                    data = new
                    {
                        budgetId     = budget.Id.ToString(),
                        budgetName   = budgetLabel,
                        scope        = budget.Scope.ToString(),
                        threshold    = thresholdToAlert,
                        currentSpend = spend,
                        budgetAmount = budget.Amount,
                        currency     = budget.Currency,
                        period       = budget.Period.ToString(),
                    },
                };

                await webhookService.DispatchAsync(
                    budget.TenancyId.Value, WebhookEventType.BudgetBreached, payload, orgId, ct);

                alertStateUpdated = true;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Failed to dispatch BudgetBreached webhook for budget {BudgetId}", budget.Id);
            }
        }

        // --- Central alert dispatcher ---
        try
        {
            var orgId = budget.OrganisationId ?? await db.AzureTenancies
                .Where(t => t.Id == budget.TenancyId)
                .Select(t => (Guid?)t.OrganisationId)
                .FirstOrDefaultAsync(ct);

            if (orgId.HasValue)
            {
                var alertPayload = new
                {
                    budgetId         = budget.Id.ToString(),
                    budgetName       = budgetLabel,
                    scope            = budget.Scope.ToString(),
                    threshold        = thresholdToAlert,
                    percentUsed      = percentUsed,
                    currentSpend     = $"{spend:N2} {budget.Currency}",
                    budgetAmount     = $"{budget.Amount:N2} {budget.Currency}",
                    period           = budget.Period.ToString(),
                    periodStart      = periodStart.ToString("dd MMM yyyy"),
                    alertTitle       = percentUsed >= 100 ? "Budget exceeded" : $"Budget alert — {thresholdToAlert}% threshold",
                    periodLabel      = $"{budget.Period} • {periodStart:MMM yyyy}",
                    topContributors  = await GetTopContributorsAsync(budget, periodStart, ct),
                };

                await alertDispatcher.DispatchAsync(new AlertEvent
                {
                    OrganisationId = orgId.Value,
                    EventType      = AlertEventType.BudgetBreached,
                    EntityId       = budget.Id.ToString(),
                    EntityStateKey = thresholdToAlert.ToString(),
                    TenancyId      = budget.TenancyId,
                    BudgetId       = budget.Id,
                    Payload        = alertPayload,
                }, ct);

                alertStateUpdated = true;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Alert dispatcher failed for budget {BudgetId} (non-fatal)", budget.Id);
        }

        if (alertStateUpdated)
        {
            await budgetRepository.UpdateAlertStateAsync(budget.Id, thresholdToAlert, periodStart, ct);
            logger.LogInformation(
                "Budget {BudgetId}: alert state updated — threshold={Threshold}, periodStart={PeriodStart}",
                budget.Id, thresholdToAlert, periodStart);
        }
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private async Task<string> GetTopContributorsAsync(Budget budget, DateOnly periodStart, CancellationToken ct)
    {
        try
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            IQueryable<ResourceDailyCost> costQuery = db.ResourceDailyCosts
                .Where(c => c.Date >= periodStart && c.Date <= today);

            switch (budget.Scope)
            {
                case BudgetScope.Tenancy when budget.TenancyId.HasValue:
                {
                    var armIds = db.AzureSubscriptions
                        .Where(s => s.TenancyId == budget.TenancyId.Value)
                        .Join(db.AllResources, s => s.SubscriptionId, r => r.SubscriptionId, (_, r) => r.ArmResourceId);
                    costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                    break;
                }
                case BudgetScope.Subscription:
                {
                    var subIds = DeserializeTargets(budget.SubscriptionTargetsJson).Select(t => t.Id).ToList();
                    if (subIds.Count == 0) return string.Empty;
                    var armIds = db.AllResources.Where(r => subIds.Contains(r.SubscriptionId)).Select(r => r.ArmResourceId);
                    costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                    break;
                }
                case BudgetScope.ResourceGroup:
                {
                    var rgTargets = DeserializeRgTargets(budget.ResourceGroupTargetsJson);
                    if (rgTargets.Count == 0) return string.Empty;
                    IQueryable<string>? armIds = null;
                    foreach (var rg in rgTargets)
                    {
                        var subId = rg.SubscriptionId;
                        var rgName = rg.Name;
                        var segment = db.AllResources
                            .Where(r => r.SubscriptionId == subId && r.ResourceGroup == rgName)
                            .Select(r => r.ArmResourceId);
                        armIds = armIds is null ? segment : armIds.Union(segment);
                    }
                    costQuery = costQuery.Where(c => armIds!.Contains(c.ResourceArmId));
                    break;
                }
                case BudgetScope.TagCollection when !string.IsNullOrWhiteSpace(budget.TagKey):
                {
                    var tagKey = budget.TagKey.Trim();
                    var tagValue = string.IsNullOrWhiteSpace(budget.TagValue) ? null : budget.TagValue.Trim();
                    // Key and value comparisons are case-insensitive (column collation).
                    var armIds = db.ResourceTags
                        .Where(t => t.Key == tagKey && (tagValue == null || t.Value == tagValue) &&
                                db.AllResources.Any(r => r.ArmResourceId == t.ArmResourceId))
                        .Select(t => t.ArmResourceId);
                    costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                    break;
                }
                default:
                    return string.Empty;
            }

            var top = await costQuery
                .GroupBy(c => c.ResourceArmId)
                .Select(g => new { ArmId = g.Key, Total = g.Sum(c => c.Cost), Currency = g.Max(c => c.Currency) })
                .OrderByDescending(x => x.Total)
                .Take(3)
                .Join(db.AllResources, x => x.ArmId, r => r.ArmResourceId, (x, r) => new { r.Name, r.ResourceTypeFriendly, x.Total, x.Currency })
                .ToListAsync(ct);

            if (top.Count == 0) return string.Empty;

            return string.Join(", ", top.Select(t =>
            {
                var label = string.IsNullOrWhiteSpace(t.Name) ? t.ResourceTypeFriendly : t.Name;
                return $"{label} (+{t.Total:N2} {t.Currency})";
            }));
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Could not compute top contributors for budget {BudgetId}", budget.Id);
            return string.Empty;
        }
    }

    private async Task<decimal> CalculateSpendAsync(Budget budget, DateOnly periodStart, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        IQueryable<ResourceDailyCost> costQuery = db.ResourceDailyCosts
            .Where(c => c.Date >= periodStart && c.Date <= today);

        switch (budget.Scope)
        {
            case BudgetScope.Tenancy when budget.TenancyId.HasValue:
            {
                var armIds = db.AzureSubscriptions
                    .Where(s => s.TenancyId == budget.TenancyId.Value)
                    .Join(db.AllResources, s => s.SubscriptionId, r => r.SubscriptionId, (_, r) => r.ArmResourceId);
                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.Subscription:
            {
                var subIds = DeserializeTargets(budget.SubscriptionTargetsJson)
                    .Select(t => t.Id).ToList();
                if (subIds.Count == 0) return 0m;

                var armIds = db.AllResources
                    .Where(r => subIds.Contains(r.SubscriptionId))
                    .Select(r => r.ArmResourceId);
                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.ResourceGroup:
            {
                var rgTargets = DeserializeRgTargets(budget.ResourceGroupTargetsJson);
                if (rgTargets.Count == 0) return 0m;

                IQueryable<string>? armIds = null;
                foreach (var rg in rgTargets)
                {
                    var subId = rg.SubscriptionId;
                    var rgName = rg.Name;
                    var segment = db.AllResources
                        .Where(r => r.SubscriptionId == subId && r.ResourceGroup == rgName)
                        .Select(r => r.ArmResourceId);
                    armIds = armIds is null ? segment : armIds.Union(segment);
                }

                costQuery = costQuery.Where(c => armIds!.Contains(c.ResourceArmId));
                break;
            }

            case BudgetScope.TagCollection when !string.IsNullOrWhiteSpace(budget.TagKey):
            {
                var tagKey = budget.TagKey.Trim();
                var tagValue = string.IsNullOrWhiteSpace(budget.TagValue) ? null : budget.TagValue.Trim();
                // Key and value comparisons are case-insensitive (column collation).
                var armIds = db.ResourceTags
                    .Where(t => t.Key == tagKey && (tagValue == null || t.Value == tagValue) &&
                                db.AllResources.Any(r => r.ArmResourceId == t.ArmResourceId))
                    .Select(t => t.ArmResourceId);
                costQuery = costQuery.Where(c => armIds.Contains(c.ResourceArmId));
                break;
            }

            default:
                return 0m;
        }

        return await costQuery.SumAsync(c => c.Cost, ct);
    }

    private static string BudgetLabel(Budget budget) => budget.Scope switch
    {
        BudgetScope.Tenancy => budget.TenancyName ?? "Tenancy budget",
        BudgetScope.ResourceGroup => FormatRgLabel(budget.ResourceGroupTargetsJson),
        BudgetScope.TagCollection => budget.TagValue is not null
            ? $"{budget.TagKey}={budget.TagValue}"
            : $"{budget.TagKey} (any value)",
        _ => FormatSubLabel(budget.SubscriptionTargetsJson),
    };

    private static string FormatSubLabel(string? json)
    {
        var targets = DeserializeTargets(json);
        return targets.Count switch
        {
            0 => "Budget",
            1 => targets[0].Name,
            _ => $"{targets[0].Name} +{targets.Count - 1} more",
        };
    }

    private static string FormatRgLabel(string? json)
    {
        var targets = DeserializeRgTargets(json);
        return targets.Count switch
        {
            0 => "Budget",
            1 => $"{targets[0].Name} ({targets[0].SubscriptionName})",
            _ => $"{targets[0].Name} +{targets.Count - 1} more",
        };
    }

    private static DateOnly GetCurrentPeriodStart(BudgetPeriod period)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        return period switch
        {
            BudgetPeriod.Monthly  => new DateOnly(today.Year, today.Month, 1),
            BudgetPeriod.Quarterly => new DateOnly(today.Year, ((today.Month - 1) / 3) * 3 + 1, 1),
            BudgetPeriod.Annual   => new DateOnly(today.Year, 1, 1),
            _                     => new DateOnly(today.Year, today.Month, 1),
        };
    }

    private static List<int> DeserializeInts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<int>>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static List<Guid> DeserializeGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<Guid>>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static IReadOnlyList<BudgetSubscriptionTarget> DeserializeTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<BudgetSubscriptionTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static IReadOnlyList<BudgetResourceGroupTarget> DeserializeRgTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<BudgetResourceGroupTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }
}
