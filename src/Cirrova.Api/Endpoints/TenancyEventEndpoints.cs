using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class TenancyEventEndpoints
{
    public static IEndpointRouteBuilder MapTenancyEventEndpoints(this IEndpointRouteBuilder app)
    {
        // GET /api/events — cross-tenancy list for the main Events page
        app.MapGet("/api/events", async (
            ITenancyEventRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            DateTime? from,
            DateTime? to,
            EventCategory? category,
            Guid? tenancyId,
            CancellationToken ct) =>
        {
            var allowedIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            IReadOnlyList<Guid> targetIds = tenancyId.HasValue
                ? (allowedIds.Contains(tenancyId.Value) ? [tenancyId.Value] : [])
                : allowedIds;

            var events = await repo.GetForTenanciesAsync(targetIds, from, to, category, ct);

            // Resolve tenancy names in one go
            var relevantIds = events.Select(e => e.TenancyId).Distinct().ToList();
            var tenancies = await tenancyRepo.GetAllAsync(relevantIds, ct);
            var tenancyNames = tenancies.ToDictionary(t => t.Id, t => t.Name);

            return Results.Ok(events.Select(e => new
            {
                e.Id,
                e.TenancyId,
                TenancyName = tenancyNames.GetValueOrDefault(e.TenancyId),
                e.OccurredAt,
                e.Title,
                e.Description,
                e.Category,
                e.TagKey,
                e.TagValue,
                e.CreatedByUserId,
                e.CreatedAt,
                e.UpdatedAt,
            }));
        })
        .WithTags("TenancyEvents")
        .WithName("GetEvents")
        .WithSummary("List event markers across all accessible tenancies.")
        .RequireAuthorization();

        // GET /api/events/can-manage — returns tenancy IDs the current user can create/edit events for
        app.MapGet("/api/events/can-manage", async (
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (currentUser.IsOrgOwner)
            {
                var allIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
                return Results.Ok(new { tenancyIds = allIds });
            }

            var memberships = await orgRepo.GetTenancyMembershipsForUserAsync(
                currentUser.UserId, currentUser.OrganisationId, ct);

            var writableIds = memberships
                .Where(m => m.Role is TenancyRole.Admin or TenancyRole.Editor)
                .Select(m => m.TenancyId)
                .ToList();

            return Results.Ok(new { tenancyIds = writableIds });
        })
        .WithTags("TenancyEvents")
        .WithName("CanManageEvents")
        .WithSummary("Returns tenancy IDs the current user can create or edit event markers for.")
        .RequireAuthorization();

        var group = app.MapGroup("/api/tenancies/{tenancyId:guid}/events")
            .WithTags("TenancyEvents")
            .RequireAuthorization();

        // GET /api/tenancies/{tenancyId}/events
        group.MapGet("/", async (
            Guid tenancyId,
            ITenancyEventRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            DateTime? from,
            DateTime? to,
            EventCategory? category,
            CancellationToken ct) =>
        {
            if (!await CanReadEventsAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.NotFound();

            var events = await repo.GetByTenancyAsync(tenancyId, from, to, category, ct);
            return Results.Ok(events.Select(Project));
        })
        .WithName("GetTenancyEvents")
        .WithSummary("List event markers for a tenancy, filterable by date range and category.");

        // GET /api/tenancies/{tenancyId}/events/{eventId}
        group.MapGet("/{eventId:guid}", async (
            Guid tenancyId,
            Guid eventId,
            ITenancyEventRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanReadEventsAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.NotFound();

            var ev = await repo.GetByIdAsync(eventId, ct);
            if (ev is null || ev.TenancyId != tenancyId) return Results.NotFound();

            return Results.Ok(Project(ev));
        })
        .WithName("GetTenancyEvent")
        .WithSummary("Get a single event marker.");

        // POST /api/tenancies/{tenancyId}/events
        group.MapPost("/", async (
            Guid tenancyId,
            CreateTenancyEventRequest request,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await HasWriteAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) == LicenceEnforcementLevel.TrialGrace)
                return Results.Problem("New events cannot be created while your trial has expired. Please upgrade to continue.", statusCode: 402);

            if (string.IsNullOrWhiteSpace(request.Title))
                return Results.BadRequest(new { error = "Title is required." });

            var tagKey   = string.IsNullOrWhiteSpace(request.TagKey)   ? null : request.TagKey.Trim();
            var tagValue = string.IsNullOrWhiteSpace(request.TagValue) ? null : request.TagValue.Trim();

            var ev = new TenancyEvent
            {
                TenancyId       = tenancyId,
                OccurredAt      = request.OccurredAt.ToUniversalTime(),
                Title           = request.Title.Trim(),
                Description     = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Category        = request.Category,
                TagKey          = tagKey,
                TagValue        = tagKey is null ? null : tagValue,
                CreatedByUserId = currentUser.UserId,
            };

            await repo.CreateAsync(ev, ct);
            auditLogger.TenancyEventCreated(ev.Id, ev.Title, tenancyId, currentUser.OrganisationId, currentUser.UserId);
            return Results.CreatedAtRoute("GetTenancyEvent", new { tenancyId, eventId = ev.Id }, Project(ev));
        })
        .WithName("CreateTenancyEvent")
        .WithSummary("Create an event marker. Requires Tenancy Editor or above. Callable via API key for CI/CD pipelines.");

        // PATCH /api/tenancies/{tenancyId}/events/{eventId}
        group.MapPatch("/{eventId:guid}", async (
            Guid tenancyId,
            Guid eventId,
            PatchTenancyEventRequest request,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await HasWriteAccessAsync(currentUser, orgRepo, tenancyId, ct))
                return Results.Forbid();

            var existing = await repo.GetByIdAsync(eventId, ct);
            if (existing is null || existing.TenancyId != tenancyId) return Results.NotFound();

            if (request.Title is not null)
            {
                if (string.IsNullOrWhiteSpace(request.Title))
                    return Results.BadRequest(new { error = "Title cannot be blank." });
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
            if (ok) auditLogger.TenancyEventUpdated(existing.Id, existing.Title, tenancyId, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.Ok(Project(existing)) : Results.NotFound();
        })
        .WithName("UpdateTenancyEvent")
        .WithSummary("Update an event marker's title, description, category, or date. Requires Tenancy Editor or above.");

        // DELETE /api/tenancies/{tenancyId}/events/{eventId}
        group.MapDelete("/{eventId:guid}", async (
            Guid tenancyId,
            Guid eventId,
            ITenancyEventRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var existing = await repo.GetByIdAsync(eventId, ct);
            if (existing is null || existing.TenancyId != tenancyId) return Results.NotFound();

            // Creators may delete their own events; admins and org owners may delete any event.
            var canDelete = existing.CreatedByUserId == currentUser.UserId
                         || await HasAdminAccessAsync(currentUser, orgRepo, tenancyId, ct);

            if (!canDelete) return Results.Forbid();

            var ok = await repo.DeleteAsync(eventId, ct);
            if (ok) auditLogger.TenancyEventDeleted(existing.Id, existing.Title, tenancyId, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteTenancyEvent")
        .WithSummary("Delete an event marker. Creators may delete their own; Tenancy Admins and Org Owners may delete any.");

        return app;
    }

    // -----------------------------------------------------------------------
    // Access helpers
    // -----------------------------------------------------------------------

    private static async Task<bool> CanReadEventsAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        // GetAllowedTenancyIdsAsync is already scoped to the caller's own organisation,
        // so it also enforces the org boundary for owners. Do not short-circuit it.
        var allowedIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
        return allowedIds.Contains(tenancyId);
    }

    private static async Task<bool> HasWriteAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenancyId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;

        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
        return membership?.Role is TenancyRole.Admin or TenancyRole.Editor;
    }

    private static async Task<bool> HasAdminAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenancyId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;

        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
        return membership?.Role is TenancyRole.Admin;
    }

    // -----------------------------------------------------------------------
    // Projection
    // -----------------------------------------------------------------------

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

    // -----------------------------------------------------------------------
    // Request DTOs
    // -----------------------------------------------------------------------

    public record CreateTenancyEventRequest(
        DateTime OccurredAt,
        string Title,
        EventCategory Category,
        string? Description = null,
        string? TagKey = null,
        string? TagValue = null);

    public record PatchTenancyEventRequest(
        string? Title = null,
        string? Description = null,
        EventCategory? Category = null,
        DateTime? OccurredAt = null,
        string? TagKey = null,
        string? TagValue = null,
        bool ClearTag = false);
}
