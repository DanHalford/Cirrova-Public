using Cirrova.Api.Mapping;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicTagEndpoints
{
    internal static IEndpointRouteBuilder MapPublicTagEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/tag-policy
        v1.MapGet("/tag-policy", async (
            ITagPolicyRepository tagRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var tags = await tagRepo.GetRequiredTagsAsync(currentUser.OrganisationId, ct);
            return Results.Ok(new
            {
                data = tags.Select(t => new { key = t.Key, description = t.Description })
            });
        })
        .WithName("PublicGetTagPolicy")
        .WithSummary("List the organisation's mandatory tags.");

        // GET /api/public/v1/resources
        v1.MapGet("/resources", async (
            IResourceRepository resourceRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? tagKey = null,
            string? tagValue = null,
            string? missingTagKey = null,
            string? resourceType = null,
            string? armResourceName = null,
            Guid? tenantId = null,
            int page = 1,
            int pageSize = 50) =>
        {
            var allowed = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct) ?? [];
            if (tenantId.HasValue && !allowed.Contains(tenantId.Value))
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var filter = new ResourceFilter(
                ResourceType:      resourceType,
                Search:            armResourceName,
                TenancyId:         tenantId,
                TagKey:            tagKey,
                TagValue:          tagValue,
                MissingTagKey:     missingTagKey,
                AllowedTenancyIds: allowed);

            var (items, total) = await resourceRepo.GetFilteredWithCostsAsync(filter, (page - 1) * pageSize, pageSize, ct);
            return Results.Ok(new { data = items.Select(r => r.ToResponse()).ToList(), page, pageSize, total });
        })
        .WithName("PublicListResources")
        .WithSummary("List resources across every tenant the key holder can access. Filter by tagKey, tagValue (with tagKey), missingTagKey, resourceType, armResourceName, tenantId.");

        return v1;
    }
}
