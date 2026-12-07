using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cirrova.Core.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Cirrova.Infrastructure.Beacon;

public sealed class BeaconWebhookService(
    IHttpClientFactory httpClientFactory,
    BeaconOptions options,
    IHostEnvironment environment,
    ILogger<BeaconWebhookService> logger) : IBeaconWebhookService
{
    private readonly bool _initialized = LogStartup(options, logger);

    public async Task SendAzureTenantConnectedAsync(
        Guid organisationId, string? azureTenantId, int? subscriptionCount,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendAzureTenantConnectedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            azureTenantId,
            summary = new { subscriptionCount }
        };

        await SendAsync("azureTenantConnected", payload, ct);
    }

    public async Task SendAzureTenantDisconnectedAsync(Guid organisationId, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendAzureTenantDisconnectedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o")
        };

        await SendAsync("azureTenantDisconnected", payload, ct);
    }

    public async Task SendFirstIngestionCompletedAsync(Guid organisationId, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendFirstIngestionCompletedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { estimatedMonthlySpendBand = (string?)null }
        };

        await SendAsync("firstIngestionCompleted", payload, ct);
    }

    public async Task SendTrialStartedAsync(
        Guid organisationId, DateTime occurredAt, DateTime? trialEndDate,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendTrialStartedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = occurredAt.ToString("o"),
            trialEndDate = trialEndDate?.ToString("o")
        };

        await SendAsync("trialStarted", payload, ct);
    }

    public async Task SendTrialExpiredAsync(Guid organisationId, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendTrialExpiredAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o")
        };

        await SendAsync("trialExpired", payload, ct);
    }

    public async Task SendBillingSucceededAsync(Guid organisationId, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendBillingSucceededAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o")
        };

        await SendAsync("billingSucceeded", payload, ct);
    }

    public async Task SendSubscriptionChangedAsync(Guid organisationId, string? licenceType, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendSubscriptionChangedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            licenceType
        };

        await SendAsync("subscriptionChanged", payload, ct);
    }

    public async Task SendUserAddedAsync(
        Guid organisationId, string? email, string? firstName, string? lastName,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendUserAddedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { email, firstName, lastName }
        };

        await SendAsync("userAdded", payload, ct);
    }

    public async Task SendUserRemovedAsync(Guid organisationId, string email, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendUserRemovedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { email }
        };

        await SendAsync("userRemoved", payload, ct);
    }

    public async Task SendAdminLoginAsync(Guid organisationId, string? email, CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendAdminLoginAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { email }
        };

        await SendAsync("adminLogin", payload, ct);
    }

    private static bool LogStartup(BeaconOptions opts, ILogger log)
    {
        if (opts.IsConfigured)
            log.LogInformation("Beacon webhook service configured: {AppUrl}", opts.AppUrl);
        else
            log.LogWarning("Beacon webhook service is not configured — webhooks will not be sent");
        return true;
    }

    public async Task SendOrganisationSignedUpAsync(
        Guid organisationId, string organisationName,
        string? source, string? country, string? plan,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendOrganisationSignedUpAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { organisationName, source, country, plan }
        };

        await SendAsync("organisationSignedUp", payload, ct);
    }

    public async Task SendOwnerAssignedAsync(
        Guid organisationId, string? firstName, string? lastName, string? email,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendOwnerAssignedAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            occurredAt = DateTime.UtcNow.ToString("o"),
            summary = new { firstName, lastName, email }
        };

        await SendAsync("ownerAssigned", payload, ct);
    }

    public async Task SendTrialNudgeEmailAsync(
        Guid organisationId, int trialDay, IReadOnlyList<(string? Name, string Email)> owners,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendTrialNudgeEmailAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            trialDay,
            owners = owners.Select(o => new { name = o.Name, email = o.Email }).ToArray(),
            summary = new { trialDay, recipientCount = owners.Count }
        };

        await SendAsync("trialNudgeEmail", payload, ct);
    }

    public async Task<string?> SendSupportCaseAsync(
        Guid organisationId, string subject, string? description, string? type, string? priority,
        string? correlationId, string? userId, string? userEmail, string? userName,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendSupportCaseAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return null;

        var payload = new
        {
            organisationId = FormatOrgId(organisationId),
            subject,
            description,
            type,
            priority,
            correlationId,
            user = new { id = userId, email = userEmail, name = userName }
        };

        var body = JsonSerializer.Serialize(payload);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var eventId = Guid.NewGuid().ToString();
        var signature = ComputeSignature(timestamp, body);
        var endpoint = $"{options.AppUrl!.TrimEnd('/')}/api/webhooks/cases";

        if (environment.IsDevelopment())
            logger.LogInformation("Beacon support case {EventId}: {Body}", eventId, body);

        try
        {
            var client = httpClientFactory.CreateClient("BeaconWebhook");
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Cirrova-Event-Id", eventId);
            request.Headers.Add("X-Cirrova-Timestamp", timestamp);
            request.Headers.Add("X-Cirrova-Signature", signature);

            var response = await client.SendAsync(request, ct);
            if (response.IsSuccessStatusCode)
            {
                var contentType = response.Content.Headers.ContentType?.MediaType;
                if (contentType is not null && contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
                {
                    var responseBody = await response.Content.ReadAsStringAsync(ct);
                    using var doc = JsonDocument.Parse(responseBody);
                    return doc.RootElement.TryGetProperty("caseId", out var caseIdEl) ? caseIdEl.GetString() : null;
                }

                logger.LogWarning("Beacon support case created but response was not JSON (Content-Type: {ContentType}); case reference unavailable", contentType);
                return null;
            }

            var errBody = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("Beacon support case returned {Status}: {Body}", (int)response.StatusCode, errBody);
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Beacon support case failed to send");
            return null;
        }
    }

    public async Task SendOrganisationImportAsync(
        Guid organisationId, string organisationName,
        string? status, string? plan, string? billingStatus,
        bool azureTenantConnected, string? azureTenantId, string? azureTenantDisplayName,
        DateTime? lastAdminLogon,
        DateTime? lastIngestionAt, string? lastIngestionStatus, bool lastIngestionCompleted,
        BeaconImportContact? owner, IReadOnlyList<BeaconImportContact> users,
        CancellationToken ct = default)
    {
        logger.LogInformation("Beacon: SendOrganisationImportAsync called (IsConfigured={IsConfigured})", options.IsConfigured);
        if (!options.IsConfigured) return;

        object? lastIngestion = lastIngestionAt.HasValue || lastIngestionStatus is not null
            ? new
            {
                occurredAt = lastIngestionAt?.ToString("o"),
                status = lastIngestionStatus,
                completed = lastIngestionCompleted
            }
            : null;

        var payload = new
        {
            organisations = new[]
            {
                new
                {
                    id = FormatOrgId(organisationId),
                    name = organisationName,
                    status,
                    plan,
                    billingStatus,
                    azureTenantConnected,
                    azureTenantId,
                    azureTenantDisplayName,
                    lastAdminLogon = lastAdminLogon?.ToString("o"),
                    lastIngestion,
                    owner = owner is null ? null : (object)new { email = owner.Email, firstName = owner.FirstName, lastName = owner.LastName },
                    users = users.Select(u => new { email = u.Email, firstName = u.FirstName, lastName = u.LastName }).ToArray()
                }
            }
        };

        var body = JsonSerializer.Serialize(payload);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var eventId = Guid.NewGuid().ToString();
        var signature = ComputeSignature(timestamp, body);
        var endpoint = $"{options.AppUrl!.TrimEnd('/')}/api/webhooks/import";

        if (environment.IsDevelopment())
            logger.LogInformation("Beacon import {EventId}: {Body}", eventId, body);

        try
        {
            var client = httpClientFactory.CreateClient("BeaconWebhook");
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Cirrova-Event-Id", eventId);
            request.Headers.Add("X-Cirrova-Timestamp", timestamp);
            request.Headers.Add("X-Cirrova-Signature", signature);

            var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Beacon import returned {Status}: {Body}", (int)response.StatusCode, responseBody);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Beacon import failed to send");
        }
    }

    private async Task SendAsync(string eventType, object payload, CancellationToken ct)
    {
        var body = JsonSerializer.Serialize(payload);
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        var eventId = Guid.NewGuid().ToString();
        var signature = ComputeSignature(timestamp, body);
        var endpoint = $"{options.AppUrl!.TrimEnd('/')}/api/webhooks/events";

        if (environment.IsDevelopment())
            logger.LogInformation(
                "Beacon webhook [{EventType}] {EventId}: {Body}",
                eventType, eventId, body);

        try
        {
            var client = httpClientFactory.CreateClient("BeaconWebhook");
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Cirrova-Event-Type", eventType);
            request.Headers.Add("X-Cirrova-Event-Id", eventId);
            request.Headers.Add("X-Cirrova-Timestamp", timestamp);
            request.Headers.Add("X-Cirrova-Signature", signature);

            var response = await client.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                var responseBody = await response.Content.ReadAsStringAsync(ct);
                logger.LogWarning(
                    "Beacon webhook [{EventType}] returned {Status}: {Body}",
                    eventType, (int)response.StatusCode, responseBody);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Beacon webhook [{EventType}] failed to send", eventType);
        }
    }

    private string ComputeSignature(string timestamp, string body)
    {
        var data = Encoding.UTF8.GetBytes($"{timestamp}.{body}");
        var key = Encoding.UTF8.GetBytes(options.WebhookSigningSecret!);
        return Convert.ToHexString(HMACSHA256.HashData(key, data)).ToLowerInvariant();
    }

    private static string FormatOrgId(Guid id) => $"org_{id:N}";
}
