using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;

namespace Cirrova.Infrastructure.Notifications;

public sealed class SlackNotificationService(
    IHttpClientFactory httpClientFactory,
    ILogger<SlackNotificationService> logger) : ISlackNotificationService
{
    public async Task SendAnomalyAlertAsync(
        string webhookUrl,
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures,
        CancellationToken ct = default)
    {
        var payload = BuildAnomalyPayload(anomaly, tenancyName, figures);
        await PostPayloadAsync(webhookUrl, payload, anomaly.Id.ToString(), ct);
    }

    public async Task<bool> SendTestAsync(string webhookUrl, string tenancyName, CancellationToken ct = default)
    {
        var payload = new
        {
            text = $"Cirrova Slack Integration — test notification for tenant *{tenancyName}*. Your Slack webhook is configured correctly.",
            blocks = new object[]
            {
                new
                {
                    type = "section",
                    text = new { type = "mrkdwn", text = $":white_check_mark: *Cirrova Slack Integration*\nTest notification for tenant *{tenancyName}*. Your Slack webhook is configured correctly." }
                }
            }
        };

        try
        {
            var client = httpClientFactory.CreateClient("SlackWebhook");
            var response = await client.PostAsJsonAsync(webhookUrl, payload, ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Slack test notification failed for tenancy {TenancyName}", tenancyName);
            return false;
        }
    }

    private static object BuildAnomalyPayload(
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures)
    {
        var fields = new List<object>
        {
            new { type = "mrkdwn", text = $"*Resource:*\n{anomaly.ResourceName}" },
            new { type = "mrkdwn", text = $"*Type:*\n{anomaly.ResourceType}" },
            new { type = "mrkdwn", text = $"*Resource group:*\n{anomaly.ResourceGroup}" },
            new { type = "mrkdwn", text = $"*Subscription:*\n{anomaly.SubscriptionName}" },
            new { type = "mrkdwn", text = $"*Tenant:*\n{tenancyName}" },
            new { type = "mrkdwn", text = $"*Baseline:*\n{figures.BaselineAvg}" },
            new { type = "mrkdwn", text = $"*Recent average:*\n{figures.RecentAvg}" },
            new { type = "mrkdwn", text = $"*Latest full day:*\n{figures.LastCompleteDay}" },
            new { type = "mrkdwn", text = $"*Change:*\n{figures.ChangeDescription}" },
            new { type = "mrkdwn", text = $"*Detected:*\n{anomaly.DetectedAt:dd MMM yyyy HH:mm} UTC" },
        };

        var blocks = new List<object>
        {
            new
            {
                type = "header",
                text = new { type = "plain_text", text = $"Cost Anomaly Detected: {anomaly.ResourceName}", emoji = true }
            },
            new
            {
                type = "section",
                fields
            }
        };

        if (!string.IsNullOrEmpty(figures.ResourceUrl))
        {
            blocks.Add(new
            {
                type = "actions",
                elements = new object[]
                {
                    new
                    {
                        type = "button",
                        text = new { type = "plain_text", text = "View in Cirrova", emoji = true },
                        url = figures.ResourceUrl
                    }
                }
            });
        }

        return new
        {
            text = $"Cost Anomaly Detected: {anomaly.ResourceName} — {figures.ChangeDescription}",
            blocks
        };
    }

    private async Task PostPayloadAsync(string webhookUrl, object payload, string anomalyId, CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient("SlackWebhook");
            var response = await client.PostAsJsonAsync(webhookUrl, payload, ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "Slack webhook returned {Status} for anomaly {AnomalyId}: {Body}",
                    (int)response.StatusCode, anomalyId, body);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to post Slack notification for anomaly {AnomalyId}", anomalyId);
        }
    }
}
