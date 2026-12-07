using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class WebhookEndpoints
{
    public static IEndpointRouteBuilder MapWebhookEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenancies/{tenancyId:guid}/webhooks")
            .WithTags("Webhooks")
            .RequireAuthorization();

        // GET /api/tenancies/{tenancyId}/webhooks
        group.MapGet("/", async (
            Guid tenancyId,
            ITenancyWebhookRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            var webhooks = await repo.GetByTenancyIdAsync(tenancyId, ct);
            return Results.Ok(webhooks.Select(ToResponse));
        })
        .WithName("GetTenancyWebhooks")
        .WithSummary("List webhook endpoints for a tenancy");

        // POST /api/tenancies/{tenancyId}/webhooks
        group.MapPost("/", async (
            Guid tenancyId,
            CreateWebhookRequest body,
            ITenancyWebhookRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest("Name is required.");

            if (string.IsNullOrWhiteSpace(body.Url) || !await IsUrlSafeAsync(body.Url))
                return Results.BadRequest("A valid, publicly reachable HTTPS URL is required.");

            if (body.EventTypes is null || body.EventTypes.Count == 0)
                return Results.BadRequest("At least one event type must be selected.");

            var signingKey = string.IsNullOrWhiteSpace(body.SigningKey)
                ? GenerateSigningKey()
                : body.SigningKey;

            var webhook = new TenancyWebhook
            {
                Id              = Guid.NewGuid(),
                TenancyId       = tenancyId,
                Name            = body.Name.Trim(),
                Url             = body.Url.Trim(),
                IsEnabled       = body.IsEnabled ?? true,
                EventTypesJson  = JsonSerializer.Serialize(body.EventTypes),
                SigningKey      = signingKey,
                CustomHeadersJson = SerialiseHeaders(body.CustomHeaders),
                CreatedAt       = DateTime.UtcNow,
            };

            await repo.CreateAsync(webhook, ct);

            var tenancy = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
            var tenancyName = tenancy.FirstOrDefault(t => t.Id == tenancyId)?.Name ?? string.Empty;
            auditLogger.WebhookCreated(webhook.Id, webhook.Name, tenancyId, currentUser.OrganisationId, currentUser.UserId);

            return Results.Created($"/api/tenancies/{tenancyId}/webhooks/{webhook.Id}", ToResponse(webhook));
        })
        .WithName("CreateTenancyWebhook")
        .WithSummary("Create a webhook endpoint for a tenancy. Requires org owner role.");

        // PUT /api/tenancies/{tenancyId}/webhooks/{webhookId}
        group.MapPut("/{webhookId:guid}", async (
            Guid tenancyId,
            Guid webhookId,
            UpdateWebhookRequest body,
            ITenancyWebhookRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var webhook = await repo.GetByIdAsync(webhookId, ct);
            if (webhook is null || webhook.TenancyId != tenancyId)
                return Results.NotFound();

            if (body.Name is not null) webhook.Name = body.Name.Trim();
            if (body.Url is not null)
            {
                if (!await IsUrlSafeAsync(body.Url))
                    return Results.BadRequest("A valid, publicly reachable HTTPS URL is required.");
                webhook.Url = body.Url.Trim();
            }
            if (body.IsEnabled is not null) webhook.IsEnabled = body.IsEnabled.Value;
            if (body.EventTypes is not null)
            {
                if (body.EventTypes.Count == 0)
                    return Results.BadRequest("At least one event type must be selected.");
                webhook.EventTypesJson = JsonSerializer.Serialize(body.EventTypes);
            }
            if (body.RotateSigningKey is true) webhook.SigningKey = GenerateSigningKey();
            if (body.CustomHeaders is not null) webhook.CustomHeadersJson = SerialiseHeaders(body.CustomHeaders);

            webhook.UpdatedAt = DateTime.UtcNow;
            await repo.UpdateAsync(webhook, ct);
            auditLogger.WebhookUpdated(webhook.Id, webhook.Name, tenancyId, currentUser.OrganisationId, currentUser.UserId);

            return Results.Ok(ToResponse(webhook));
        })
        .WithName("UpdateTenancyWebhook")
        .WithSummary("Update a webhook endpoint. Requires org owner role.");

        // DELETE /api/tenancies/{tenancyId}/webhooks/{webhookId}
        group.MapDelete("/{webhookId:guid}", async (
            Guid tenancyId,
            Guid webhookId,
            ITenancyWebhookRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var webhook = await repo.GetByIdAsync(webhookId, ct);
            if (webhook is null || webhook.TenancyId != tenancyId)
                return Results.NotFound();

            await repo.DeleteAsync(webhookId, ct);
            auditLogger.WebhookDeleted(webhook.Id, webhook.Name, tenancyId, currentUser.OrganisationId, currentUser.UserId);

            return Results.NoContent();
        })
        .WithName("DeleteTenancyWebhook")
        .WithSummary("Delete a webhook endpoint. Requires org owner role.");

        // POST /api/tenancies/{tenancyId}/webhooks/{webhookId}/test
        group.MapPost("/{webhookId:guid}/test", async (
            Guid tenancyId,
            Guid webhookId,
            ITenancyWebhookRepository repo,
            IWebhookService webhookService,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var webhook = await repo.GetByIdAsync(webhookId, ct);
            if (webhook is null || webhook.TenancyId != tenancyId)
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenancyId, ct);
            var tenancyName = tenancy?.Name ?? string.Empty;

            var success = await webhookService.SendTestAsync(webhook, tenancyName, ct);
            return success
                ? Results.Ok(new { message = "Test webhook delivered successfully." })
                : Results.Problem("The webhook endpoint returned an error. Check the URL and try again.", statusCode: 502);
        })
        .WithName("TestTenancyWebhook")
        .WithSummary("Send a test payload to a webhook endpoint. Requires org owner role.");

        return app;
    }

    private static async Task<bool> CanAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        // Always verify the tenancy belongs to the caller's own organisation first.
        var orgTenancies = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
        if (!orgTenancies.Any(t => t.Id == tenancyId))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
        return membership?.Role == TenancyRole.Admin;
    }

    private static object ToResponse(TenancyWebhook w) => new
    {
        id              = w.Id,
        tenancyId       = w.TenancyId,
        name            = w.Name,
        url             = w.Url,
        isEnabled       = w.IsEnabled,
        eventTypes      = w.EventTypes,
        signingKey      = w.SigningKey,
        customHeaders   = w.CustomHeaders,
        createdAt       = w.CreatedAt,
        updatedAt       = w.UpdatedAt,
    };

    private static string GenerateSigningKey() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static string? SerialiseHeaders(Dictionary<string, string>? headers)
    {
        if (headers is null || headers.Count == 0) return null;
        var clean = headers
            .Where(kv => !string.IsNullOrWhiteSpace(kv.Key) && !string.IsNullOrWhiteSpace(kv.Value))
            .ToDictionary(kv => kv.Key.Trim(), kv => kv.Value.Trim());
        return clean.Count > 0 ? JsonSerializer.Serialize(clean) : null;
    }

    private static async Task<bool> IsUrlSafeAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme != Uri.UriSchemeHttps)
            return false;

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost);
            if (addresses.Length == 0) return false;

            foreach (var address in addresses)
            {
                if (IsBlockedAddress(address))
                    return false;
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsBlockedAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;

        // Normalise IPv4-mapped IPv6 (::ffff:x.x.x.x) to plain IPv4.
        if (address.AddressFamily == AddressFamily.InterNetworkV6 && address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (address.AddressFamily == AddressFamily.InterNetwork)
        {
            var b = address.GetAddressBytes();
            return b[0] == 0                                        // 0.0.0.0/8
                || b[0] == 10                                       // 10.0.0.0/8
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)      // 100.64.0.0/10 CGNAT
                || b[0] == 127                                      // 127.0.0.0/8
                || (b[0] == 169 && b[1] == 254)                    // 169.254.0.0/16 link-local / cloud metadata
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)      // 172.16.0.0/12
                || (b[0] == 192 && b[1] == 168)                    // 192.168.0.0/16
                || (b[0] == 198 && b[1] >= 18 && b[1] <= 19)      // 198.18.0.0/15 benchmarking
                || b[0] >= 224;                                     // multicast + reserved
        }

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return address.IsIPv6LinkLocal                          // fe80::/10
                || address.Equals(IPAddress.IPv6Loopback)          // ::1
                || (address.GetAddressBytes()[0] & 0xFE) == 0xFC;  // fc00::/7 unique local
        }

        return true; // block unknown address families
    }
}

public sealed record CreateWebhookRequest(
    string? Name,
    string? Url,
    bool? IsEnabled,
    List<WebhookEventType>? EventTypes,
    string? SigningKey,
    Dictionary<string, string>? CustomHeaders);

public sealed record UpdateWebhookRequest(
    string? Name,
    string? Url,
    bool? IsEnabled,
    List<WebhookEventType>? EventTypes,
    bool? RotateSigningKey,
    Dictionary<string, string>? CustomHeaders);
