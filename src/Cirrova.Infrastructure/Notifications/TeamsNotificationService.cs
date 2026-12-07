using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;

namespace Cirrova.Infrastructure.Notifications;

public sealed class TeamsNotificationService(
    IHttpClientFactory httpClientFactory,
    ILogger<TeamsNotificationService> logger) : ITeamsNotificationService
{
    public async Task SendAnomalyAlertAsync(
        string webhookUrl,
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures,
        CancellationToken ct = default)
    {
        var card = BuildAnomalyCard(anomaly, tenancyName, figures);
        await PostCardAsync(webhookUrl, card, anomaly.Id.ToString(), ct);
    }

    public async Task<bool> SendTestAsync(string webhookUrl, string tenancyName, CancellationToken ct = default)
    {
        var card = new
        {
            type = "message",
            attachments = new[]
            {
                new
                {
                    contentType = "application/vnd.microsoft.card.adaptive",
                    content = new
                    {
                        schema = "http://adaptivecards.io/schemas/adaptive-card.json",
                        type = "AdaptiveCard",
                        version = "1.4",
                        body = new object[]
                        {
                            new { type = "TextBlock", text = "Cirrova Teams Integration", size = "Large", weight = "Bolder" },
                            new { type = "TextBlock", text = $"Test notification for tenant **{tenancyName}**. Your Teams webhook is configured correctly.", wrap = true },
                        }
                    }
                }
            }
        };

        try
        {
            var client = httpClientFactory.CreateClient("TeamsWebhook");
            var response = await client.PostAsJsonAsync(webhookUrl, card, ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Teams test notification failed for tenancy {TenancyName}", tenancyName);
            return false;
        }
    }

    private static object BuildAnomalyCard(
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures)
    {
        var facts = new List<object>
        {
            new { title = "Resource",     value = anomaly.ResourceName },
            new { title = "Type",         value = anomaly.ResourceType },
            new { title = "Resource group", value = anomaly.ResourceGroup },
            new { title = "Subscription", value = anomaly.SubscriptionName },
            new { title = "Tenant",       value = tenancyName },
            new { title = "Baseline",     value = figures.BaselineAvg },
            new { title = "Recent average", value = figures.RecentAvg },
            new { title = "Latest full day", value = figures.LastCompleteDay },
            new { title = "Change",       value = figures.ChangeDescription },
            new { title = "Detected",     value = anomaly.DetectedAt.ToString("dd MMM yyyy HH:mm UTC") },
        };

        var actions = new List<object>();
        if (!string.IsNullOrEmpty(figures.ResourceUrl))
        {
            actions.Add(new
            {
                type = "Action.OpenUrl",
                title = "View in Cirrova",
                url = figures.ResourceUrl
            });
        }

        var bodyBlocks = new List<object>
        {
            new
            {
                type = "TextBlock",
                text = $"Cost Anomaly Detected: {anomaly.ResourceName}",
                size = "Large",
                weight = "Bolder",
                color = "Attention",
                wrap = true,
            },
            new
            {
                type = "FactSet",
                facts
            }
        };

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
                        schema = "http://adaptivecards.io/schemas/adaptive-card.json",
                        type = "AdaptiveCard",
                        version = "1.4",
                        body = bodyBlocks,
                        actions
                    }
                }
            }
        };
    }

    private async Task PostCardAsync(string webhookUrl, object card, string anomalyId, CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient("TeamsWebhook");
            var response = await client.PostAsJsonAsync(webhookUrl, card, ct);
            if (!response.IsSuccessStatusCode)
            {
                var body = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "Teams webhook returned {Status} for anomaly {AnomalyId}: {Body}",
                    (int)response.StatusCode, anomalyId, body);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to post Teams notification for anomaly {AnomalyId}", anomalyId);
        }
    }
}
