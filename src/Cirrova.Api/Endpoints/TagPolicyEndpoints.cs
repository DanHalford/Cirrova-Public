using Cirrova.Api.Extensions;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Tagging;

namespace Cirrova.Api.Endpoints;

public static class TagPolicyEndpoints
{
    private const int MaxRequiredTags = 25;
    private const int MaxKeyLength = 512;

    public static IEndpointRouteBuilder MapTagPolicyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tag-policy")
            .WithTags("Tag Policy")
            .RequireAuthorization();

        // GET /api/tag-policy
        group.MapGet("/", async (
            ITagPolicyRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var tags = await repo.GetRequiredTagsAsync(currentUser.OrganisationId, ct);
            return Results.Ok(new { requiredTags = tags.Select(ProjectTag) });
        })
        .WithName("GetTagPolicy")
        .WithSummary("Get the organisation's mandatory tag policy.");

        // PUT /api/tag-policy
        group.MapPut("/", async (
            UpdateTagPolicyRequest body,
            ITagPolicyRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var tags = (body.RequiredTags ?? [])
                .Where(t => !string.IsNullOrWhiteSpace(t.Key))
                .Select(t => (Key: t.Key.Trim(), t.Description))
                .ToList();

            if (tags.Count > MaxRequiredTags)
                return Results.BadRequest($"A tag policy can have at most {MaxRequiredTags} mandatory tags.");
            if (tags.Any(t => t.Key.Length > MaxKeyLength))
                return Results.BadRequest($"Tag keys can be at most {MaxKeyLength} characters.");
            if (tags.Any(t => t.Description is { Length: > 500 }))
                return Results.BadRequest("Descriptions can be at most 500 characters.");

            var saved = await repo.ReplaceRequiredTagsAsync(currentUser.OrganisationId, tags, ct);
            return Results.Ok(new { requiredTags = saved.Select(ProjectTag) });
        })
        .WithName("UpdateTagPolicy")
        .WithSummary("Replace the organisation's mandatory tag list. Org owners only.");

        // GET /api/tag-policy/compliance
        group.MapGet("/compliance", async (
            ITagPolicyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowed = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var required = await repo.GetRequiredTagsAsync(currentUser.OrganisationId, ct);

            var summary = await repo.GetComplianceAsync(allowed ?? [], required.Select(t => t.Key).ToList(), ct);
            return Results.Ok(summary);
        })
        .WithName("GetTagCompliance")
        .WithSummary("Mandatory tag compliance across the tenancies the caller can access.");

        // -----------------------------------------------------------------------
        // Admin (org owner): resource-type tag support reference list
        // -----------------------------------------------------------------------
        var admin = app.MapGroup("/api/admin/platform/tag-support")
            .WithTags("Admin")
            .RequireAuthorization(AuthExtensions.OrgOwnerPolicy);

        // GET /api/admin/platform/tag-support?search=&supportsTags=
        admin.MapGet("/", async (
            ITagPolicyRepository repo,
            CancellationToken ct,
            string? search = null,
            bool? supportsTags = null) =>
        {
            var rows = await repo.GetTypeSupportAsync(search, supportsTags, ct);
            return Results.Ok(rows.Take(1000).Select(r => new
            {
                r.ArmResourceType, r.SupportsTags, r.Source, r.Notes, r.UpdatedAt
            }));
        })
        .WithName("ListTagSupport")
        .WithSummary("Admin: list the resource-type tag support reference list (first 1000 matches).");

        // PUT /api/admin/platform/tag-support/{**armResourceType}
        admin.MapPut("/{**armResourceType}", async (
            string armResourceType,
            SetTagSupportRequest body,
            ITagPolicyRepository repo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(armResourceType) || !armResourceType.Contains('/') || armResourceType.Length > 200)
                return Results.BadRequest("armResourceType must look like 'microsoft.provider/type'.");

            var row = await repo.SetOverrideAsync(armResourceType, body.SupportsTags, body.Notes, ct);
            return Results.Ok(new { row.ArmResourceType, row.SupportsTags, row.Source, row.Notes, row.UpdatedAt });
        })
        .WithName("SetTagSupportOverride")
        .WithSummary("Admin: override whether a resource type supports tags.");

        // DELETE /api/admin/platform/tag-support/{**armResourceType}
        admin.MapDelete("/{**armResourceType}", async (
            string armResourceType,
            ITagPolicyRepository repo,
            CancellationToken ct) =>
            await repo.ClearOverrideAsync(armResourceType, ct) ? Results.NoContent() : Results.NotFound())
        .WithName("ClearTagSupportOverride")
        .WithSummary("Admin: remove an override, reverting to the Microsoft list.");

        return app;
    }

    private static object ProjectTag(RequiredTag t) => new { t.Key, t.Description, t.SortOrder };

    public record UpdateTagPolicyRequest(List<RequiredTagRequest>? RequiredTags);
    public record RequiredTagRequest(string Key, string? Description);
    public record SetTagSupportRequest(bool SupportsTags, string? Notes);
}
