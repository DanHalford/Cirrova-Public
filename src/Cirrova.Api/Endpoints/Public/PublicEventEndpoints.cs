using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicEventEndpoints
{
    internal static IEndpointRouteBuilder MapPublicEventEndpoints(this IEndpointRouteBuilder v1)
    {
        var group = v1.MapGroup("/tenants/{tenantId:guid}/events")
            .WithTags("PublicApi");

        // GET /api/public/v1/tenants/{tenantId}/events
        group.MapGet("/", async (
            Guid tenantId,
            ITenancyEventRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            DateTime? from = null,
            DateTime? to = null,
            EventCategory? category = null,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!await CanReadEventsAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var events = await repo.GetByTenancyAsync(tenantId, from, to, category, ct);
            var total = events.Count;
            var data = events.Skip((page - 1) * pageSize).Take(pageSize).Select(Project).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicGetTenantEvents")
        .WithSummary("List event markers for a tenant.");

        // GET /api/public/v1/tenants/{tenantId}/events/{eventId}
        group.MapGet("/{eventId:guid}", async (
            Guid tenantId,
            Guid eventId,
            ITenancyEventRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanReadEventsAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var ev = await repo.GetByIdAsync(eventId, ct);
            if (ev is null || ev.TenancyId != tenantId) return Results.NotFound();

            return Results.Ok(Project(ev));
        })
        .WithName("PublicGetTenantEvent")
        .WithSummary("Get a single event marker.");

        // POST /api/public/v1/tenants/{tenantId}/events
        group.MapPost("/", async (
            Guid tenantId,
            CreatePublicEventRequest request,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await HasWriteAccessAsync(currentUser, orgRepo, tenantId, ct))
                return Results.Json(new { error = "You do not have write access to this tenant." }, statusCode: 403);

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Json(new { error = "Organisation not found." }, statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) == LicenceEnforcementLevel.TrialGrace)
                return Results.Json(new { error = "New events cannot be created while your trial has expired. Please upgrade to continue." }, statusCode: 402);

            if (string.IsNullOrWhiteSpace(request.Title))
                return Results.Json(new { error = "Title is required." }, statusCode: 400);

            var tagKey   = string.IsNullOrWhiteSpace(request.TagKey)   ? null : request.TagKey.Trim();
            var tagValue = string.IsNullOrWhiteSpace(request.TagValue) ? null : request.TagValue?.Trim();

            var ev = new TenancyEvent
            {
                TenancyId       = tenantId,
                OccurredAt      = request.OccurredAt.ToUniversalTime(),
                Title           = request.Title.Trim(),
                Description     = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Category        = request.Category,
                TagKey          = tagKey,
                TagValue        = tagKey is null ? null : tagValue,
                CreatedByUserId = currentUser.UserId,
            };

            await repo.CreateAsync(ev, ct);
            auditLogger.TenancyEventCreated(ev.Id, ev.Title, tenantId, currentUser.OrganisationId, currentUser.UserId);
            return Results.CreatedAtRoute("PublicGetTenantEvent", new { tenantId, eventId = ev.Id }, Project(ev));
        })
        .WithName("PublicCreateTenantEvent")
        .WithSummary("Create an event marker. Primary use case: CI/CD deploy markers. Requires Editor or above.");

        // PATCH /api/public/v1/tenants/{tenantId}/events/{eventId}
        group.MapPatch("/{eventId:guid}", async (
            Guid tenantId,
            Guid eventId,
            PatchPublicEventRequest request,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await HasWriteAccessAsync(currentUser, orgRepo, tenantId, ct))
                return Results.Json(new { error = "You do not have write access to this tenant." }, statusCode: 403);

            var existing = await repo.GetByIdAsync(eventId, ct);
            if (existing is null || existing.TenancyId != tenantId) return Results.NotFound();

            if (request.Title is not null)
            {
                if (string.IsNullOrWhiteSpace(request.Title))
                    return Results.Json(new { error = "Title cannot be blank." }, statusCode: 400);
                existing.Title = request.Title.Trim();
            }

            if (request.Description is not null)
                existing.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();

            if (request.Category.HasValue)
                existing.Category = request.Category.Value;

            if (request.OccurredAt.HasValue)
                existing.OccurredAt = request.OccurredAt.Value.ToUniversalTime();

            if (request.ClearTag)
            {
                existing.TagKey   = null;
                existing.TagValue = null;
            }
            else if (request.TagKey is not null)
            {
                existing.TagKey   = string.IsNullOrWhiteSpace(request.TagKey)   ? null : request.TagKey.Trim();
                existing.TagValue = string.IsNullOrWhiteSpace(request.TagValue) ? null : request.TagValue?.Trim();
                if (existing.TagKey is null) existing.TagValue = null;
            }

            var ok = await repo.UpdateAsync(existing, ct);
            if (ok) auditLogger.TenancyEventUpdated(existing.Id, existing.Title, tenantId, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.Ok(Project(existing)) : Results.NotFound();
        })
        .WithName("PublicUpdateTenantEvent")
        .WithSummary("Update an event marker. Requires Editor or above.");

        // DELETE /api/public/v1/tenants/{tenantId}/events/{eventId}
        group.MapDelete("/{eventId:guid}", async (
            Guid tenantId,
            Guid eventId,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var existing = await repo.GetByIdAsync(eventId, ct);
            if (existing is null || existing.TenancyId != tenantId) return Results.NotFound();

            var canDelete = existing.CreatedByUserId == currentUser.UserId
                         || await HasAdminAccessAsync(currentUser, orgRepo, tenantId, ct);

            if (!canDelete) return Results.Json(new { error = "You do not have permission to delete this event." }, statusCode: 403);

            var ok = await repo.DeleteAsync(eventId, ct);
            if (ok) auditLogger.TenancyEventDeleted(existing.Id, existing.Title, tenantId, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("PublicDeleteTenantEvent")
        .WithSummary("Delete an event marker. Creators or Tenant Admins may delete.");

        return v1;
    }

    private static async Task<bool> CanReadEventsAsync(
        ICurrentUser currentUser, IOrganisationRepository orgRepo, Guid tenantId, CancellationToken ct)
    {
        // GetAllowedTenancyIdsAsync is already scoped to the caller's own organisation,
        // so it also enforces the org boundary for owners. Do not short-circuit it.
        var allowedIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
        return allowedIds.Contains(tenantId);
    }

    private static async Task<bool> HasWriteAccessAsync(
        ICurrentUser currentUser, IOrganisationRepository orgRepo, Guid tenantId, CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenantId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenantId, ct);
        return membership?.Role is TenancyRole.Admin or TenancyRole.Editor;
    }

    private static async Task<bool> HasAdminAccessAsync(
        ICurrentUser currentUser, IOrganisationRepository orgRepo, Guid tenantId, CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenantId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenantId, ct);
        return membership?.Role is TenancyRole.Admin;
    }

    private static object Project(TenancyEvent ev) => new
    {
        ev.Id,
        ev.TenancyId,
        ev.OccurredAt,
        ev.Title,
        ev.Description,
        ev.Category,
        ev.TagKey,
        ev.TagValue,
        ev.CreatedByUserId,
        ev.CreatedAt,
        ev.UpdatedAt,
    };

    public record CreatePublicEventRequest(
        DateTime OccurredAt,
        string Title,
        EventCategory Category,
        string? Description = null,
        string? TagKey = null,
        string? TagValue = null);

    public record PatchPublicEventRequest(
        string? Title = null,
        string? Description = null,
        EventCategory? Category = null,
        DateTime? OccurredAt = null,
        string? TagKey = null,
        string? TagValue = null,
        bool ClearTag = false);
}
