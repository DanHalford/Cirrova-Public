using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Alerting;
using Cirrova.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Alerting;

/// <summary>
/// Central alert router. Evaluates enabled org-level rules against an incoming
/// <see cref="AlertEvent"/>, deduplicates against prior deliveries, and dispatches
/// to each configured channel.
/// </summary>
public class AlertDispatcher(
    IAlertRuleRepository ruleRepository,
    IAlertChannelRepository channelRepository,
    IPlatformSettingsRepository platformSettingsRepository,
    IUserRepository userRepository,
    IEmailService? emailService,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<AlertDispatcher> logger) : IAlertDispatcher
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public async Task DispatchAsync(AlertEvent alertEvent, CancellationToken ct = default)
    {
        var rules = await ruleRepository.GetEnabledByOrganisationAndEventAsync(
            alertEvent.OrganisationId, alertEvent.EventType, ct);

        if (rules.Count == 0)
        {
            logger.LogDebug("No enabled alert rules for org {OrgId} event {EventType}",
                alertEvent.OrganisationId, alertEvent.EventType);
            return;
        }

        foreach (var rule in rules)
        {
            try
            {
                await DispatchRuleAsync(rule, alertEvent, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Alert rule {RuleId} dispatch failed (non-fatal)", rule.Id);
            }
        }
    }

    public async Task<(bool Success, string? Error)> SendTestToChannelAsync(
        AlertChannel channel, CancellationToken ct = default)
    {
        var testEvent = new AlertEvent
        {
            OrganisationId = channel.OrganisationId,
            EventType      = AlertEventType.ChannelTest,
            EntityId       = $"test-{Guid.NewGuid()}",
            EntityStateKey = "test",
            Payload        = new
            {
                channelName = channel.Name,
                channelType = channel.Type.ToString(),
                sentAt      = DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"),
            },
        };

        var (status, error) = await SendToChannelAsync(channel, testEvent, ct);
        return (status == AlertDeliveryStatus.Delivered, error);
    }

    public async Task<IReadOnlyList<AlertRuleTestResult>> SendTestForRuleAsync(
        AlertRule rule, CancellationToken ct = default)
    {
        var channelIds = DeserializeGuids(rule.ChannelIdsJson);
        var results = new List<AlertRuleTestResult>(channelIds.Count);
        if (channelIds.Count == 0) return results;

        // One sample event reused across every channel, so each renders the same content
        // through its own template. Scope matching and dedup are deliberately skipped: the
        // sample has no real entity behind it, and a test must never suppress a live alert.
        var sampleEvent = BuildSampleEvent(rule);

        foreach (var channelId in channelIds)
        {
            var channel = await channelRepository.GetByIdAsync(channelId, ct);

            if (channel is null || channel.OrganisationId != rule.OrganisationId)
            {
                results.Add(new AlertRuleTestResult(
                    channelId, "Unknown channel", null, false, "Channel no longer exists."));
                continue;
            }

            if (!channel.IsEnabled)
            {
                results.Add(new AlertRuleTestResult(
                    channel.Id, channel.Name, channel.Type, false,
                    "Channel is disabled, so live alerts would not be delivered to it either."));
                continue;
            }

            try
            {
                var (status, error) = await SendToChannelAsync(channel, sampleEvent, ct);
                results.Add(new AlertRuleTestResult(
                    channel.Id, channel.Name, channel.Type,
                    status == AlertDeliveryStatus.Delivered, error));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex,
                    "Rule test send failed for rule {RuleId} channel {ChannelId}", rule.Id, channelId);
                results.Add(new AlertRuleTestResult(
                    channel.Id, channel.Name, channel.Type, false, ex.Message));
            }
        }

        return results;
    }

    // -------------------------------------------------------------------------

    private async Task DispatchRuleAsync(AlertRule rule, AlertEvent alertEvent, CancellationToken ct)
    {
        if (!MatchesScope(rule, alertEvent))
            return;

        var channelIds = DeserializeGuids(rule.ChannelIdsJson);
        if (channelIds.Count == 0)
        {
            logger.LogDebug("Alert rule {RuleId} has no channels configured", rule.Id);
            return;
        }

        foreach (var channelId in channelIds)
        {
            try
            {
                // Dedup is per channel x event instance, across every rule. A rule fanning out
                // to several channels must reach all of them, but a channel shared by several
                // matching rules must only be delivered to once — recipients want one alert per
                // channel per event, not one per rule that happened to match.
                var alreadyDelivered = await ruleRepository.DeliveryExistsAsync(
                    channelId, alertEvent.EntityId, alertEvent.EntityStateKey, ct);

                if (alreadyDelivered)
                {
                    logger.LogDebug(
                        "Channel {ChannelId} already delivered entity {EntityId} state {StateKey}; skipping for rule {RuleId}",
                        channelId, alertEvent.EntityId, alertEvent.EntityStateKey, rule.Id);
                    continue;
                }

                var channel = await channelRepository.GetByIdAsync(channelId, ct);
                if (channel is null || !channel.IsEnabled)
                    continue;

                var (status, error) = await SendToChannelAsync(channel, alertEvent, ct);

                await ruleRepository.RecordDeliveryAsync(new AlertRuleDelivery
                {
                    AlertRuleId    = rule.Id,
                    AlertChannelId = channelId,
                    EventType      = alertEvent.EventType,
                    EntityId       = alertEvent.EntityId,
                    EntityStateKey = alertEvent.EntityStateKey,
                    Status         = status,
                    ErrorMessage   = error,
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex,
                    "Failed to deliver alert rule {RuleId} to channel {ChannelId}", rule.Id, channelId);
            }
        }
    }

    private async Task<(AlertDeliveryStatus Status, string? Error)> SendToChannelAsync(
        AlertChannel channel, AlertEvent alertEvent, CancellationToken ct)
    {
        return channel.Type switch
        {
            AlertChannelType.Email   => await SendEmailAsync(channel, alertEvent, ct),
            AlertChannelType.Teams   => await SendTeamsAsync(channel, alertEvent, ct),
            AlertChannelType.Slack   => await SendSlackAsync(channel, alertEvent, ct),
            AlertChannelType.Webhook => await SendWebhookAsync(channel, alertEvent, ct),
            _ => (AlertDeliveryStatus.Failed, $"Unknown channel type: {channel.Type}"),
        };
    }

    // -------------------------------------------------------------------------
    // Scope matching
    // -------------------------------------------------------------------------

    private static bool MatchesScope(AlertRule rule, AlertEvent alertEvent)
    {
        if (string.IsNullOrWhiteSpace(rule.ScopeJson))
            return true;

        AlertScope? scope;
        try { scope = JsonSerializer.Deserialize<AlertScope>(rule.ScopeJson, JsonOptions); }
        catch { return true; }

        if (scope is null) return true;

        return alertEvent.EventType switch
        {
            AlertEventType.AnomalyDetected or AlertEventType.AnomalyResolved =>
                MatchesAnomalyScope(scope, alertEvent),
            AlertEventType.InsightRaised =>
                MatchesAnomalyScope(scope, alertEvent),
            AlertEventType.BudgetBreached =>
                MatchesBudgetScope(scope, alertEvent),
            AlertEventType.SnapshotFailed =>
                MatchesSnapshotScope(scope, alertEvent),
            _ => true,
        };
    }

    private static bool MatchesAnomalyScope(AlertScope scope, AlertEvent alertEvent)
    {
        if (scope.TenancyIds is { Length: > 0 } tenancies
            && (!alertEvent.TenancyId.HasValue || !tenancies.Contains(alertEvent.TenancyId.Value)))
            return false;

        if (scope.SubscriptionIds is { Length: > 0 } subs
            && (alertEvent.SubscriptionId is null || !subs.Contains(alertEvent.SubscriptionId, StringComparer.OrdinalIgnoreCase)))
            return false;

        if (scope.ResourceGroupNames is { Length: > 0 } rgs
            && (alertEvent.ResourceGroupName is null || !rgs.Contains(alertEvent.ResourceGroupName, StringComparer.OrdinalIgnoreCase)))
            return false;

        if (scope.TagFilters is { Count: > 0 } tagFilters)
        {
            if (alertEvent.Tags is null) return false;
            foreach (var (key, value) in tagFilters)
            {
                if (!alertEvent.Tags.TryGetValue(key, out var tagValue)) return false;
                if (!string.IsNullOrEmpty(value) && !string.Equals(tagValue, value, StringComparison.OrdinalIgnoreCase))
                    return false;
            }
        }

        return true;
    }

    private static bool MatchesBudgetScope(AlertScope scope, AlertEvent alertEvent)
    {
        if (scope.BudgetIds is { Length: > 0 } budgets)
            return alertEvent.BudgetId.HasValue && budgets.Contains(alertEvent.BudgetId.Value);
        return true;
    }

    private static bool MatchesSnapshotScope(AlertScope scope, AlertEvent alertEvent)
    {
        if (scope.TenancyIds is { Length: > 0 } tenancies)
            return alertEvent.TenancyId.HasValue && tenancies.Contains(alertEvent.TenancyId.Value);
        return true;
    }

    // -------------------------------------------------------------------------
    // Channel senders
    // -------------------------------------------------------------------------

    private async Task<(AlertDeliveryStatus, string?)> SendEmailAsync(
        AlertChannel channel, AlertEvent alertEvent, CancellationToken ct)
    {
        if (emailService is null)
            return (AlertDeliveryStatus.Failed, "Email service not configured");

        EmailChannelConfig? config;
        try { config = JsonSerializer.Deserialize<EmailChannelConfig>(channel.ConfigJson ?? "{}", JsonOptions); }
        catch (Exception ex) { return (AlertDeliveryStatus.Failed, $"Invalid email config: {ex.Message}"); }

        if (config is null || config.Recipients.Length == 0)
            return (AlertDeliveryStatus.Failed, "No recipients configured");

        var platformSettings = await platformSettingsRepository.GetAsync(ct);
        if (string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
            return (AlertDeliveryStatus.Failed, "Platform sender email not configured");

        var (subject, templateName, tokens) = BuildEmailContent(alertEvent);

        string body;
        try { body = EmailTemplateRenderer.Render(templateName, tokens); }
        catch (Exception ex) { return (AlertDeliveryStatus.Failed, $"Template render failed: {ex.Message}"); }

        var errors = new List<string>();
        foreach (var recipient in config.Recipients)
        {
            try
            {
                await emailService.SendAsync(
                    fromAddress:       platformSettings.EmailSenderAddress,
                    fromDisplayName:   platformSettings.EmailSenderDisplayName ?? platformSettings.EmailSenderAddress,
                    toAddress:         recipient.Email,
                    toDisplayName:     recipient.DisplayName ?? recipient.Email,
                    subject:           subject,
                    htmlBody:          body,
                    cancellationToken: ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                errors.Add($"{recipient.Email}: {ex.Message}");
                logger.LogWarning(ex, "Failed to send alert email to {Email}", recipient.Email);
            }
        }

        return errors.Count == 0
            ? (AlertDeliveryStatus.Delivered, null)
            : (AlertDeliveryStatus.Failed, string.Join("; ", errors));
    }

    private async Task<(AlertDeliveryStatus, string?)> SendTeamsAsync(
        AlertChannel channel, AlertEvent alertEvent, CancellationToken ct)
    {
        IncomingWebhookChannelConfig? config;
        try { config = JsonSerializer.Deserialize<IncomingWebhookChannelConfig>(channel.ConfigJson ?? "{}", JsonOptions); }
        catch (Exception ex) { return (AlertDeliveryStatus.Failed, $"Invalid Teams config: {ex.Message}"); }

        if (config is null || string.IsNullOrWhiteSpace(config.WebhookUrl))
            return (AlertDeliveryStatus.Failed, "Webhook URL not configured");

        var card = BuildTeamsCard(alertEvent);
        try
        {
            var client = httpClientFactory.CreateClient("AlertTeamsWebhook");
            var response = await client.PostAsJsonAsync(config.WebhookUrl, card, ct);
            if (response.IsSuccessStatusCode)
                return (AlertDeliveryStatus.Delivered, null);

            var body = await response.Content.ReadAsStringAsync(ct);
            return (AlertDeliveryStatus.Failed, $"HTTP {(int)response.StatusCode}: {body[..Math.Min(body.Length, 200)]}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (AlertDeliveryStatus.Failed, ex.Message);
        }
    }

    private async Task<(AlertDeliveryStatus, string?)> SendSlackAsync(
        AlertChannel channel, AlertEvent alertEvent, CancellationToken ct)
    {
        IncomingWebhookChannelConfig? config;
        try { config = JsonSerializer.Deserialize<IncomingWebhookChannelConfig>(channel.ConfigJson ?? "{}", JsonOptions); }
        catch (Exception ex) { return (AlertDeliveryStatus.Failed, $"Invalid Slack config: {ex.Message}"); }

        if (config is null || string.IsNullOrWhiteSpace(config.WebhookUrl))
            return (AlertDeliveryStatus.Failed, "Webhook URL not configured");

        var payload = BuildSlackPayload(alertEvent);
        try
        {
            var client = httpClientFactory.CreateClient("AlertSlackWebhook");
            var response = await client.PostAsJsonAsync(config.WebhookUrl, payload, ct);
            if (response.IsSuccessStatusCode)
                return (AlertDeliveryStatus.Delivered, null);

            var body = await response.Content.ReadAsStringAsync(ct);
            return (AlertDeliveryStatus.Failed, $"HTTP {(int)response.StatusCode}: {body[..Math.Min(body.Length, 200)]}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (AlertDeliveryStatus.Failed, ex.Message);
        }
    }

    private async Task<(AlertDeliveryStatus, string?)> SendWebhookAsync(
        AlertChannel channel, AlertEvent alertEvent, CancellationToken ct)
    {
        WebhookChannelConfig? config;
        try { config = JsonSerializer.Deserialize<WebhookChannelConfig>(channel.ConfigJson ?? "{}", JsonOptions); }
        catch (Exception ex) { return (AlertDeliveryStatus.Failed, $"Invalid webhook config: {ex.Message}"); }

        if (config is null || string.IsNullOrWhiteSpace(config.Url))
            return (AlertDeliveryStatus.Failed, "Webhook URL not configured");

        var payload = new
        {
            eventType  = alertEvent.EventType.ToString(),
            eventId    = Guid.NewGuid().ToString(),
            occurredAt = DateTime.UtcNow.ToString("o"),
            data       = alertEvent.Payload,
        };

        var json = JsonSerializer.Serialize(payload, JsonOptions);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        try
        {
            var client = httpClientFactory.CreateClient("AlertWebhook");
            using var request = new HttpRequestMessage(HttpMethod.Post, config.Url) { Content = content };

            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
            request.Headers.Add("X-Cirrova-Event-Type", alertEvent.EventType.ToString());
            request.Headers.Add("X-Cirrova-Timestamp", timestamp);

            if (!string.IsNullOrWhiteSpace(config.SigningKey))
            {
                var sig = ComputeHmac(config.SigningKey, $"{timestamp}.{json}");
                request.Headers.Add("X-Cirrova-Signature", $"sha256={sig}");
            }

            if (config.CustomHeaders is not null)
                foreach (var (k, v) in config.CustomHeaders)
                    request.Headers.TryAddWithoutValidation(k, v);

            var response = await client.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
                return (AlertDeliveryStatus.Delivered, null);

            var body = await response.Content.ReadAsStringAsync(ct);
            return (AlertDeliveryStatus.Failed, $"HTTP {(int)response.StatusCode}: {body[..Math.Min(body.Length, 200)]}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (AlertDeliveryStatus.Failed, ex.Message);
        }
    }

    // -------------------------------------------------------------------------
    // Content builders
    // -------------------------------------------------------------------------

    private string AppUrl => configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;

    /// <summary>
    /// Returns the deep link supplied on the event payload, falling back to
    /// <paramref name="fallbackPath"/> on the configured app URL. Never returns "#": an
    /// anchor with a placeholder href gets stripped or rendered inert by mail clients.
    /// </summary>
    private string ResolveLink(string? payloadUrl, string fallbackPath)
    {
        if (!string.IsNullOrWhiteSpace(payloadUrl)) return payloadUrl;
        return string.IsNullOrEmpty(AppUrl) ? string.Empty : $"{AppUrl}{fallbackPath}";
    }

    /// <summary>
    /// Marker woven into the most prominent field of every sample notification so a rule test
    /// can never be mistaken for a real alert by whoever receives it.
    /// </summary>
    private const string SampleMarker = "[TEST]";

    /// <summary>
    /// Builds a fully-populated sample event for a rule's event type. Every token the email
    /// templates and Teams/Slack cards look up is supplied, so the test renders exactly like
    /// a live alert rather than a page of "Unknown"/"N/A" placeholders.
    /// </summary>
    private AlertEvent BuildSampleEvent(AlertRule rule)
    {
        var now = DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC");
        var anomaliesUrl = string.IsNullOrEmpty(AppUrl) ? string.Empty : $"{AppUrl}/anomalies";

        object payload = rule.EventType switch
        {
            AlertEventType.AnomalyDetected => new
            {
                anomalyId         = Guid.Empty,
                resourceName      = $"{SampleMarker} sample-vm-01",
                resourceType      = "Virtual machine",
                resourceGroup     = "rg-sample-workload",
                subscriptionId    = "00000000-0000-0000-0000-000000000000",
                subscriptionName  = "Sample subscription",
                tenancyName       = "Sample tenant",
                severity          = "High",
                baselineAvg       = "4.10 GBP/day",
                recentAvg         = "31.55 GBP/day (last 7 days)",
                lastCompleteDay   = $"33.90 GBP on {DateTime.UtcNow.AddDays(-1):dd MMM}",
                changeDescription = "669% above baseline average",
                currency          = "GBP",
                detail            = "Sample data generated by a rule test — no real anomaly was detected.",
                detectedAt        = now,
                resourceUrl       = anomaliesUrl,
            },

            AlertEventType.AnomalyResolved => new
            {
                anomalyId        = Guid.Empty,
                resourceName     = $"{SampleMarker} sample-vm-01",
                resourceGroup    = "rg-sample-workload",
                subscriptionName = "Sample subscription",
                tenancyName      = "Sample tenant",
                resolvedAt       = now,
                resourceUrl      = anomaliesUrl,
            },

            AlertEventType.BudgetBreached => new
            {
                budgetName      = $"{SampleMarker} Sample monthly budget",
                threshold       = "90",
                percentUsed     = "92%",
                currentSpend    = "4,612.00 GBP",
                budgetAmount    = "5,000.00 GBP",
                period          = "Monthly",
                periodLabel     = "Monthly",
                periodStart     = DateTime.UtcNow.ToString("01 MMM yyyy"),
                topContributors = string.Empty,
            },

            AlertEventType.SnapshotFailed => new
            {
                tenancyName = $"{SampleMarker} Sample tenant",
                failedAt    = now,
                errorDetail = "Sample data generated by a rule test — no snapshot actually failed.",
            },

            AlertEventType.InsightRaised => new
            {
                resourceName           = $"{SampleMarker} sample-disk-01",
                resourceType           = "Managed disk",
                resourceGroup          = "rg-sample-workload",
                subscriptionName       = "Sample subscription",
                tenancyName            = "Sample tenant",
                category               = "Idle resource",
                severity               = "Medium",
                estimatedMonthlySaving = "18.40",
                currency               = "GBP",
                detail                 = "Sample data generated by a rule test — no real insight was raised.",
                detectedAt             = now,
            },

            _ => new
            {
                channelName = $"{SampleMarker} {rule.Name}",
                channelType = rule.EventType.ToString(),
                sentAt      = now,
            },
        };

        return new AlertEvent
        {
            OrganisationId = rule.OrganisationId,
            EventType      = rule.EventType,
            EntityId       = $"rule-test-{Guid.NewGuid()}",
            EntityStateKey = "rule-test",
            Payload        = payload,
        };
    }

    private (string Subject, string TemplateName, Dictionary<string, string> Tokens) BuildEmailContent(
        AlertEvent alertEvent)
    {
        var payload = alertEvent.Payload;
        var json = JsonSerializer.Serialize(payload, JsonOptions);

        return alertEvent.EventType switch
        {
            AlertEventType.AnomalyDetected => BuildAnomalyDetectedEmail(json),
            AlertEventType.AnomalyResolved => BuildAnomalyResolvedEmail(json),
            AlertEventType.BudgetBreached  => BuildBudgetBreachedEmail(json),
            AlertEventType.SnapshotFailed  => BuildSnapshotFailedEmail(json),
            AlertEventType.ChannelTest     => BuildChannelTestEmail(json),
            AlertEventType.InsightRaised   => BuildInsightRaisedEmail(json),
            _ => ("Cirrova Alert", "alert-generic.html", []),
        };
    }

    private (string, string, Dictionary<string, string>) BuildAnomalyDetectedEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        return (
            $"Cost anomaly detected: {d.GetValueOrDefault("resourceName", "Unknown resource")}",
            "anomaly-alert.html",
            new Dictionary<string, string>
            {
                ["ResourceName"]      = d.GetValueOrDefault("resourceName", "Unknown"),
                ["ResourceType"]      = d.GetValueOrDefault("resourceType", "Unknown"),
                ["ResourceGroup"]     = d.GetValueOrDefault("resourceGroup", "Unknown"),
                ["SubscriptionName"]  = d.GetValueOrDefault("subscriptionName", "Unknown"),
                ["TenancyName"]       = d.GetValueOrDefault("tenancyName", "Unknown"),
                ["BaselineAvg"]       = d.GetValueOrDefault("baselineAvg", "N/A"),
                ["RecentAvg"]         = d.GetValueOrDefault("recentAvg", "N/A"),
                ["LastCompleteDay"]   = d.GetValueOrDefault("lastCompleteDay", "N/A"),
                ["ChangeDescription"] = d.GetValueOrDefault("changeDescription", "N/A"),
                ["DetectedAt"]        = d.GetValueOrDefault("detectedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC")),
                ["ResourceUrl"]       = ResolveLink(d.GetValueOrDefault("resourceUrl"), "/anomalies"),
            });
    }

    private (string, string, Dictionary<string, string>) BuildAnomalyResolvedEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        return (
            $"Cost anomaly resolved: {d.GetValueOrDefault("resourceName", "Unknown resource")}",
            "anomaly-resolved.html",
            new Dictionary<string, string>
            {
                ["ResourceName"]  = d.GetValueOrDefault("resourceName", "Unknown"),
                ["ResourceGroup"] = d.GetValueOrDefault("resourceGroup", "Unknown"),
                ["TenancyName"]   = d.GetValueOrDefault("tenancyName", "Unknown"),
                ["ResolvedAt"]    = d.GetValueOrDefault("resolvedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC")),
                ["ResourceUrl"]   = ResolveLink(d.GetValueOrDefault("resourceUrl"), "/anomalies"),
            });
    }

    private (string, string, Dictionary<string, string>) BuildBudgetBreachedEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        var threshold = d.GetValueOrDefault("threshold", "100");
        var budgetName = d.GetValueOrDefault("budgetName", "Budget");
        var alertTitle = d.GetValueOrDefault("alertTitle",
            int.TryParse(threshold, out var t) && t >= 100 ? "Budget exceeded" : $"Budget alert — {threshold}% threshold");
        return (
            int.TryParse(threshold, out var t2) && t2 >= 100
                ? $"Budget exceeded: {budgetName}"
                : $"Budget alert ({threshold}% threshold): {budgetName}",
            "budget-alert.html",
            new Dictionary<string, string>
            {
                ["RecipientName"]   = "",
                ["BudgetName"]      = budgetName,
                ["Threshold"]       = $"{threshold}%",
                ["PercentUsed"]     = d.GetValueOrDefault("percentUsed", threshold + "%"),
                ["CurrentSpend"]    = d.GetValueOrDefault("currentSpend", "N/A"),
                ["BudgetAmount"]    = d.GetValueOrDefault("budgetAmount", "N/A"),
                ["Period"]          = d.GetValueOrDefault("period", "Monthly"),
                ["PeriodStart"]     = d.GetValueOrDefault("periodStart", "N/A"),
                ["AlertTitle"]      = alertTitle,
                ["PeriodLabel"]     = d.GetValueOrDefault("periodLabel", d.GetValueOrDefault("period", "Monthly")),
                ["TopContributors"] = d.GetValueOrDefault("topContributors", string.Empty),
                ["AppUrl"]          = AppUrl,
            });
    }

    private (string, string, Dictionary<string, string>) BuildSnapshotFailedEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        return (
            $"Snapshot failed: {d.GetValueOrDefault("tenancyName", "Unknown tenancy")}",
            "snapshot-failed.html",
            new Dictionary<string, string>
            {
                ["TenancyName"] = d.GetValueOrDefault("tenancyName", "Unknown"),
                ["FailedAt"]    = d.GetValueOrDefault("failedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC")),
                ["ErrorDetail"] = d.GetValueOrDefault("errorDetail", "No details available"),
                ["AppUrl"]      = AppUrl,
            });
    }

    private (string, string, Dictionary<string, string>) BuildChannelTestEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        return (
            "Cirrova alert channel test",
            "channel-test.html",
            new Dictionary<string, string>
            {
                ["ChannelName"] = d.GetValueOrDefault("channelName", "Unknown"),
                ["ChannelType"] = d.GetValueOrDefault("channelType", "Unknown"),
                ["SentAt"]      = d.GetValueOrDefault("sentAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC")),
                ["AppUrl"]      = AppUrl,
            });
    }

    private (string, string, Dictionary<string, string>) BuildInsightRaisedEmail(string payloadJson)
    {
        var d = ParsePayload(payloadJson);
        var resourceName = d.GetValueOrDefault("resourceName", "Unknown resource");
        var category     = d.GetValueOrDefault("category", "Unknown");
        return (
            $"New insight: {category} — {resourceName}",
            "insight-raised.html",
            new Dictionary<string, string>
            {
                ["ResourceName"]           = resourceName,
                ["ResourceType"]           = d.GetValueOrDefault("resourceType", "Unknown"),
                ["ResourceGroup"]          = d.GetValueOrDefault("resourceGroup", "Unknown"),
                ["SubscriptionName"]       = d.GetValueOrDefault("subscriptionName", "Unknown"),
                ["TenancyName"]            = d.GetValueOrDefault("tenancyName", "Unknown"),
                ["Category"]               = category,
                ["Severity"]               = d.GetValueOrDefault("severity", "Unknown"),
                ["EstimatedMonthlySaving"] = d.GetValueOrDefault("estimatedMonthlySaving", ""),
                ["Currency"]               = d.GetValueOrDefault("currency", ""),
                ["Detail"]                 = d.GetValueOrDefault("detail", ""),
                ["DetectedAt"]             = d.GetValueOrDefault("detectedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC")),
                ["AppUrl"]                 = AppUrl,
            });
    }

    private object BuildTeamsCard(AlertEvent alertEvent)
    {
        var (title, color, facts, description) = BuildCardContent(alertEvent);

        // Adaptive Card facts must be serialised as objects with "title"/"value" properties.
        // Tuple element names exist only at compile time and tuple items are fields, so a
        // List<(string, string)> serialises as a run of empty objects and the card renders
        // with a heading and nothing else — project into anonymous objects instead.
        var factSet = facts.Select(f => new { title = f.title, value = f.value }).ToArray();

        var body = new List<object>
        {
            new { type = "TextBlock", text = title, size = "Large", weight = "Bolder", color, wrap = true },
            new { type = "FactSet", facts = factSet },
        };

        if (!string.IsNullOrEmpty(description))
            body.Add(new { type = "TextBlock", text = description, wrap = true, spacing = "Medium", isSubtle = true });

        var actions = new List<object>();
        var (actionTitle, actionUrl) = BuildCardAction(alertEvent);
        if (!string.IsNullOrEmpty(actionUrl))
            actions.Add(new { type = "Action.OpenUrl", title = actionTitle, url = actionUrl });

        return new
        {
            type = "message",
            attachments = new[]
            {
                new
                {
                    contentType = "application/vnd.microsoft.card.adaptive",
                    content = new
                    {
                        schema  = "http://adaptivecards.io/schemas/adaptive-card.json",
                        type    = "AdaptiveCard",
                        version = "1.4",
                        body    = body.ToArray(),
                        actions = actions.Count > 0 ? actions.ToArray() : null,
                    },
                },
            },
        };
    }

    private object BuildSlackPayload(AlertEvent alertEvent)
    {
        var (title, _, facts, description) = BuildCardContent(alertEvent);

        var blocks = new List<object>
        {
            new { type = "header", text = new { type = "plain_text", text = title } },
            new { type = "section", fields = facts.Select(f => new { type = "mrkdwn", text = $"*{f.title}*\n{f.value}" }).ToArray() },
        };

        if (!string.IsNullOrEmpty(description))
            blocks.Add(new { type = "section", text = new { type = "mrkdwn", text = description } });

        var (actionTitle, actionUrl) = BuildCardAction(alertEvent);
        if (!string.IsNullOrEmpty(actionUrl))
            blocks.Add(new
            {
                type = "actions",
                elements = new[] { new { type = "button", text = new { type = "plain_text", text = actionTitle }, url = actionUrl } },
            });

        return new { text = title, blocks = blocks.ToArray() };
    }

    /// <summary>
    /// The deep link rendered as the card's call-to-action button. Anomaly and insight alerts
    /// carry a resource-level URL in their payload; other event types fall back to the relevant
    /// section of the app. Returns an empty URL when no app URL is configured, in which case
    /// the card is sent without an action.
    /// </summary>
    private (string Title, string Url) BuildCardAction(AlertEvent alertEvent)
    {
        var json = JsonSerializer.Serialize(alertEvent.Payload, JsonOptions);
        var d = ParsePayload(json);

        return alertEvent.EventType switch
        {
            AlertEventType.AnomalyDetected or AlertEventType.AnomalyResolved =>
                ("View in Cirrova", ResolveLink(d.GetValueOrDefault("resourceUrl"), "/anomalies")),
            AlertEventType.InsightRaised =>
                ("View insights", ResolveLink(null, "/insights")),
            AlertEventType.BudgetBreached =>
                ("View budgets", ResolveLink(null, "/budgets")),
            _ => (string.Empty, string.Empty),
        };
    }

    private static (string Title, string Color, List<(string title, string value)> Facts, string? Description) BuildCardContent(
        AlertEvent alertEvent)
    {
        var json = JsonSerializer.Serialize(alertEvent.Payload, JsonOptions);
        var d = ParsePayload(json);

        return alertEvent.EventType switch
        {
            AlertEventType.AnomalyDetected => (
                $"Cost Anomaly Detected: {d.GetValueOrDefault("resourceName", "Unknown")}",
                "Attention",
                [
                    ("Resource",    d.GetValueOrDefault("resourceName", "Unknown")),
                    ("Type",        d.GetValueOrDefault("resourceType", "Unknown")),
                    ("Group",       d.GetValueOrDefault("resourceGroup", "Unknown")),
                    ("Subscription",d.GetValueOrDefault("subscriptionName", "Unknown")),
                    ("Tenant",      d.GetValueOrDefault("tenancyName", "Unknown")),
                    ("Baseline",    d.GetValueOrDefault("baselineAvg", "N/A")),
                    ("Recent average",  d.GetValueOrDefault("recentAvg", "N/A")),
                    ("Latest full day", d.GetValueOrDefault("lastCompleteDay", "N/A")),
                    ("Change",      d.GetValueOrDefault("changeDescription", "N/A")),
                    ("Detected",    d.GetValueOrDefault("detectedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"))),
                ],
                null),

            AlertEventType.AnomalyResolved => (
                $"Cost Anomaly Resolved: {d.GetValueOrDefault("resourceName", "Unknown")}",
                "Good",
                [
                    ("Resource",  d.GetValueOrDefault("resourceName", "Unknown")),
                    ("Group",     d.GetValueOrDefault("resourceGroup", "Unknown")),
                    ("Tenant",    d.GetValueOrDefault("tenancyName", "Unknown")),
                    ("Resolved",  d.GetValueOrDefault("resolvedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"))),
                ],
                null),

            AlertEventType.BudgetBreached => (
                $"Budget Alert: {d.GetValueOrDefault("budgetName", "Unknown budget")} at {d.GetValueOrDefault("threshold", "?")}%",
                "Warning",
                [
                    ("Budget",     d.GetValueOrDefault("budgetName", "Unknown")),
                    ("Threshold",  $"{d.GetValueOrDefault("threshold", "?")}%"),
                    ("Spend",      d.GetValueOrDefault("currentSpend", "N/A")),
                    ("Period",     d.GetValueOrDefault("period", "N/A")),
                ],
                null),

            AlertEventType.SnapshotFailed => (
                $"Snapshot Failed: {d.GetValueOrDefault("tenancyName", "Unknown tenancy")}",
                "Attention",
                [
                    ("Tenant",   d.GetValueOrDefault("tenancyName", "Unknown")),
                    ("Time",     d.GetValueOrDefault("failedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"))),
                    ("Detail",   d.GetValueOrDefault("errorDetail", "No details")),
                ],
                null),

            AlertEventType.ChannelTest => (
                "Cirrova alert channel test",
                "Good",
                [
                    ("Channel", d.GetValueOrDefault("channelName", "Unknown")),
                    ("Type",    d.GetValueOrDefault("channelType", "Unknown")),
                    ("Sent",    d.GetValueOrDefault("sentAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"))),
                    ("Status",  "This channel is configured correctly and working."),
                ],
                null),

            AlertEventType.InsightRaised => (
                $"New insight: {d.GetValueOrDefault("category", "Unknown")} — {d.GetValueOrDefault("resourceName", "Unknown")}",
                "Warning",
                [
                    ("Resource",      d.GetValueOrDefault("resourceName", "Unknown")),
                    ("Type",          d.GetValueOrDefault("resourceType", "Unknown")),
                    ("Resource group",d.GetValueOrDefault("resourceGroup", "Unknown")),
                    ("Subscription",  d.GetValueOrDefault("subscriptionName", "Unknown")),
                    ("Tenant",        d.GetValueOrDefault("tenancyName", "Unknown")),
                    ("Category",      d.GetValueOrDefault("category", "Unknown")),
                    ("Severity",      d.GetValueOrDefault("severity", "Unknown")),
                    ("Est. saving/mo",string.IsNullOrEmpty(d.GetValueOrDefault("estimatedMonthlySaving", ""))
                        ? "N/A"
                        : $"{d.GetValueOrDefault("currency", "")} {d.GetValueOrDefault("estimatedMonthlySaving", "")}".Trim()),
                    ("Detected",      d.GetValueOrDefault("detectedAt", DateTime.UtcNow.ToString("dd MMM yyyy HH:mm UTC"))),
                ],
                d.GetValueOrDefault("detail", null)),

            _ => ("Cirrova Alert", "Default", [], null),
        };
    }

    // -------------------------------------------------------------------------
    // Helpers
    // -------------------------------------------------------------------------

    private static Dictionary<string, string> ParsePayload(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var prop in doc.RootElement.EnumerateObject())
                result[prop.Name] = prop.Value.ValueKind == JsonValueKind.String
                    ? prop.Value.GetString() ?? ""
                    : prop.Value.ToString();
            return result;
        }
        catch { return []; }
    }

    private static string ComputeHmac(string key, string data)
    {
        var keyBytes  = Encoding.UTF8.GetBytes(key);
        var dataBytes = Encoding.UTF8.GetBytes(data);
        var hash      = HMACSHA256.HashData(keyBytes, dataBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static List<Guid> DeserializeGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<Guid>>(json, JsonOptions) ?? []; }
        catch { return []; }
    }
}
