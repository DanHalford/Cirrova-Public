using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Notifications;

public sealed class WebhookService(
    ITenancyWebhookRepository repository,
    IAuditLogger auditLogger,
    IHttpClientFactory httpClientFactory,
    ILogger<WebhookService> logger) : IWebhookService
{
    private static readonly TimeSpan[] RetryIntervals =
    [
        TimeSpan.FromSeconds(60),
        TimeSpan.FromMinutes(5),
        TimeSpan.FromMinutes(15),
        TimeSpan.FromMinutes(30),
        TimeSpan.FromMinutes(60),
        TimeSpan.FromMinutes(120),
    ];

    private const int MaxAttempts = 7; // 1 initial + 6 retries

    public async Task DispatchAsync(
        Guid tenancyId,
        WebhookEventType eventType,
        object payload,
        Guid? organisationId,
        CancellationToken ct = default)
    {
        var webhooks = await repository.GetEnabledForEventAsync(tenancyId, eventType, ct);
        if (webhooks.Count == 0) return;

        var payloadJson = JsonSerializer.Serialize(payload);

        foreach (var webhook in webhooks)
        {
            var deliveryId = Guid.NewGuid();
            var (success, statusCode, responseBody, error) =
                await AttemptDeliveryAsync(webhook, deliveryId.ToString(), eventType.ToString(), payloadJson, ct);

            var delivery = new TenancyWebhookDelivery
            {
                Id              = deliveryId,
                WebhookId       = webhook.Id,
                TenancyId       = tenancyId,
                EventType       = eventType.ToString(),
                Payload         = payloadJson,
                AttemptNumber   = 1,
                AttemptedAt     = DateTime.UtcNow,
                Status          = success ? WebhookDeliveryStatus.Delivered : WebhookDeliveryStatus.Retrying,
                NextRetryAt     = success ? null : DateTime.UtcNow.Add(RetryIntervals[0]),
                ResponseStatusCode = statusCode,
                ResponseBody    = responseBody,
                ErrorMessage    = error,
            };

            await repository.CreateDeliveryAsync(delivery, ct);
            auditLogger.WebhookDeliveryAttempted(webhook.Id, eventType.ToString(), 1, success, organisationId);
        }
    }

    public async Task<bool> SendTestAsync(TenancyWebhook webhook, string tenancyName, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            eventType   = "test",
            eventId     = Guid.NewGuid().ToString(),
            occurredAt  = DateTime.UtcNow.ToString("o"),
            tenancyId   = webhook.TenancyId.ToString(),
            tenancyName,
            data        = new { message = "This is a test webhook from Cirrova." },
        });

        var (success, _, _, _) = await AttemptDeliveryAsync(
            webhook, Guid.NewGuid().ToString(), "test", payload, ct);
        return success;
    }

    public async Task RetryPendingDeliveriesAsync(CancellationToken ct = default)
    {
        var pending = await repository.GetPendingRetriesAsync(ct);
        if (pending.Count == 0) return;

        logger.LogInformation("Retrying {Count} pending webhook delivery attempt(s)", pending.Count);

        foreach (var delivery in pending)
        {
            TenancyWebhook? webhook;
            try { webhook = await repository.GetByIdAsync(delivery.WebhookId, ct); }
            catch { webhook = null; }

            if (webhook is null || !webhook.IsEnabled)
            {
                delivery.Status       = WebhookDeliveryStatus.Failed;
                delivery.ErrorMessage = "Webhook endpoint was disabled or deleted.";
                delivery.NextRetryAt  = null;
                await repository.UpdateDeliveryAsync(delivery, ct);
                continue;
            }

            var (success, statusCode, responseBody, error) = await AttemptDeliveryAsync(
                webhook, delivery.Id.ToString(), delivery.EventType, delivery.Payload, ct);

            delivery.AttemptNumber++;
            delivery.AttemptedAt       = DateTime.UtcNow;
            delivery.ResponseStatusCode = statusCode;
            delivery.ResponseBody      = responseBody;
            delivery.ErrorMessage      = error;

            if (success)
            {
                delivery.Status      = WebhookDeliveryStatus.Delivered;
                delivery.NextRetryAt = null;
            }
            else if (delivery.AttemptNumber >= MaxAttempts)
            {
                delivery.Status      = WebhookDeliveryStatus.Failed;
                delivery.NextRetryAt = null;
            }
            else
            {
                delivery.NextRetryAt = DateTime.UtcNow.Add(RetryIntervals[delivery.AttemptNumber - 1]);
            }

            await repository.UpdateDeliveryAsync(delivery, ct);
            auditLogger.WebhookDeliveryAttempted(webhook.Id, delivery.EventType, delivery.AttemptNumber, success, null);
        }
    }

    private async Task<(bool success, int? statusCode, string? responseBody, string? error)> AttemptDeliveryAsync(
        TenancyWebhook webhook,
        string eventId,
        string eventType,
        string payloadJson,
        CancellationToken ct)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var signature = ComputeSignature(webhook.SigningKey, timestamp, payloadJson);

        try
        {
            var client = httpClientFactory.CreateClient("CustomerWebhook");
            using var request = new HttpRequestMessage(HttpMethod.Post, webhook.Url)
            {
                Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
            };

            request.Headers.Add("X-Cirrova-Event-Id", eventId);
            request.Headers.Add("X-Cirrova-Event-Type", eventType);
            request.Headers.Add("X-Cirrova-Timestamp", timestamp);
            request.Headers.Add("X-Cirrova-Signature", $"sha256={signature}");

            foreach (var (name, value) in webhook.CustomHeaders)
                request.Headers.TryAddWithoutValidation(name, value);

            var response = await client.SendAsync(request, ct);
            var body     = await response.Content.ReadAsStringAsync(ct);
            if (body.Length > 1000) body = body[..1000];

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning(
                    "Webhook {WebhookId} returned {Status} for event {EventType}: {Body}",
                    webhook.Id, (int)response.StatusCode, eventType, body);
            }

            return (response.IsSuccessStatusCode, (int)response.StatusCode, body, null);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Webhook {WebhookId} delivery failed for event {EventType}", webhook.Id, eventType);
            return (false, null, null, ex.Message);
        }
    }

    private static string ComputeSignature(string signingKey, string timestamp, string body)
    {
        var data = Encoding.UTF8.GetBytes($"{timestamp}.{body}");
        var key  = Encoding.UTF8.GetBytes(signingKey);
        return Convert.ToHexString(HMACSHA256.HashData(key, data)).ToLowerInvariant();
    }
}
