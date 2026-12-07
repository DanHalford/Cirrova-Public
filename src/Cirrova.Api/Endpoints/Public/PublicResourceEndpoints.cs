using Cirrova.Api.Mapping;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicResourceEndpoints
{
    internal static IEndpointRouteBuilder MapPublicResourceEndpoints(this IEndpointRouteBuilder v1)
    {
        // -----------------------------------------------------------------------
        // Subscriptions
        // -----------------------------------------------------------------------

        // GET /api/public/v1/tenants/{tenantId}/subscriptions
        v1.MapGet("/tenants/{tenantId:guid}/subscriptions", async (
            Guid tenantId,
            ITenancyRepository repo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var all = await repo.GetSubscriptionsAsync([tenantId], ct);
            var total = all.Count;
            var data = all.Skip((page - 1) * pageSize).Take(pageSize).Select(s => s.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenantSubscriptions")
        .WithSummary("List all Azure subscriptions in the tenant.");

        // GET /api/public/v1/tenants/{tenantId}/subscriptions/{subscriptionId}
        v1.MapGet("/tenants/{tenantId:guid}/subscriptions/{subscriptionId}", async (
            Guid tenantId,
            string subscriptionId,
            ITenancyRepository repo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var all = await repo.GetSubscriptionsAsync([tenantId], ct);
            var sub = all.FirstOrDefault(s =>
                string.Equals(s.SubscriptionId, subscriptionId, StringComparison.OrdinalIgnoreCase));

            return sub is null ? Results.NotFound() : Results.Ok(sub.ToResponse());
        })
        .WithName("PublicGetTenantSubscription")
        .WithSummary("Get a subscription by id.");

        // -----------------------------------------------------------------------
        // Resource Groups
        // -----------------------------------------------------------------------

        // GET /api/public/v1/tenants/{tenantId}/resource-groups
        v1.MapGet("/tenants/{tenantId:guid}/resource-groups", async (
            Guid tenantId,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var all = await resourceRepo.GetResourceGroupSummariesAsync(subscriptionId, tenantId, [tenantId], ct);
            var total = all.Count;
            var data = all.Skip((page - 1) * pageSize).Take(pageSize).Select(s => s.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenantResourceGroups")
        .WithSummary("List all resource groups in the tenant. Filter by ?subscriptionId=.");

        // GET /api/public/v1/tenants/{tenantId}/resource-groups/{resourceGroupName}
        v1.MapGet("/tenants/{tenantId:guid}/resource-groups/{resourceGroupName}", async (
            Guid tenantId,
            string resourceGroupName,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var all = await resourceRepo.GetResourceGroupSummariesAsync(null, tenantId, [tenantId], ct);
            var rg = all.FirstOrDefault(g =>
                string.Equals(g.ResourceGroup, resourceGroupName, StringComparison.OrdinalIgnoreCase));

            return rg is null ? Results.NotFound() : Results.Ok(rg.ToResponse());
        })
        .WithName("PublicGetTenantResourceGroup")
        .WithSummary("Get a resource group by name.");

        // -----------------------------------------------------------------------
        // Resources
        // -----------------------------------------------------------------------

        // GET /api/public/v1/tenants/{tenantId}/resources
        v1.MapGet("/tenants/{tenantId:guid}/resources", async (
            Guid tenantId,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            string? resourceGroupId = null,
            string? armResourceName = null,
            string? resourceType = null,
            string? tagKey = null,
            string? tagValue = null,
            string? missingTagKey = null,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);
            var skip = (page - 1) * pageSize;

            var filter = new ResourceFilter(
                SubscriptionId:   subscriptionId,
                ResourceGroup:    resourceGroupId,
                ResourceType:     resourceType,
                Search:           armResourceName,
                TenancyId:        tenantId,
                TagKey:           tagKey,
                TagValue:         tagValue,
                MissingTagKey:    missingTagKey,
                AllowedTenancyIds: [tenantId]);

            var (items, total) = await resourceRepo.GetFilteredWithCostsAsync(filter, skip, pageSize, ct);
            var data = items.Select(r => r.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenantResources")
        .WithSummary("List all resources in the tenant. Filter by subscriptionId, resourceGroupId, armResourceName, resourceType, tagKey, tagValue (with tagKey), missingTagKey.");

        // GET /api/public/v1/tenants/{tenantId}/resources/{resourceId}
        v1.MapGet("/tenants/{tenantId:guid}/resources/{resourceId:guid}", async (
            Guid tenantId,
            Guid resourceId,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var resource = await resourceRepo.GetByIdAsync(resourceId, ct);
            if (resource is null) return Results.NotFound();

            // The resource is looked up by GUID alone, so it must be shown to belong to one of
            // this tenancy's subscriptions — otherwise any resource in any organisation is readable.
            var subscriptions = await tenancyRepo.GetSubscriptionsAsync([tenantId], ct);
            if (!subscriptions.Any(s => string.Equals(s.SubscriptionId, resource.Resource.SubscriptionId, StringComparison.OrdinalIgnoreCase)))
                return Results.NotFound();

            return Results.Ok(resource.ToResponse());
        })
        .WithName("PublicGetTenantResource")
        .WithSummary("Get a resource by id.");

        return v1;
    }

    private static async Task<bool> CanAccessTenancyAsync(
        ICurrentUser currentUser, IOrganisationRepository orgRepo, Guid tenantId, CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenantId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenantId, ct);
        return membership is not null;
    }
}
