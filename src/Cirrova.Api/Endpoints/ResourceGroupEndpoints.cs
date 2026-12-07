using Cirrova.Api.Mapping;
using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class ResourceGroupEndpoints
{
    public static IEndpointRouteBuilder MapResourceGroupEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/resource-groups")
            .WithTags("Resource Groups")
            .RequireAuthorization();

        // GET /api/resource-groups
        group.MapGet("/", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            Guid? tenancyId = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var summaries = await repo.GetResourceGroupSummariesAsync(subscriptionId, tenancyId, allowedTenancyIds, ct);
            return Results.Ok(summaries.Select(s => s.ToResponse()).ToList());
        })
        .WithName("GetResourceGroups")
        .WithSummary("List resource groups with resource count and total estimated monthly cost, optionally scoped to a subscription");

        // GET /api/resource-groups/{name}/resources
        group.MapGet("/{name}/resources", async (
            string name,
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 100,
            string? subscriptionId = null,
            string? resourceType = null,
            string? location = null,
            string? search = null,
            decimal? minMonthlyCost = null,
            decimal? maxMonthlyCost = null,
            string sortBy = "resourcetype",
            string sortDir = "asc",
            bool includeDeleted = false) =>
        {
            take = Math.Clamp(take, 1, 500);
            skip = Math.Max(0, skip);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new { resourceGroup = name, skip, take, total = 0, items = new List<object>() });

            var filter = new ResourceFilter(
                SubscriptionId: subscriptionId,
                ResourceGroup: name,
                ResourceType: resourceType,
                Location: location,
                Search: search,
                MinMonthlyCost: minMonthlyCost,
                MaxMonthlyCost: maxMonthlyCost,
                SortBy: sortBy,
                SortDir: sortDir,
                AllowedTenancyIds: allowedTenancyIds,
                IncludeDeleted: includeDeleted);

            var (items, total) = await repo.GetFilteredWithCostsAsync(filter, skip, take, ct);

            return Results.Ok(new
            {
                resourceGroup = name,
                skip,
                take,
                total,
                items = items.Select(r => r.ToResponse()).ToList()
            });
        })
        .WithName("GetResourcesByResourceGroup")
        .WithSummary("Get resources for a specific resource group, with optional filtering, sorting and pagination");

        // GET /api/resource-groups/last30day-costs
        group.MapGet("/last30day-costs", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var rows = await repo.GetLast30DayCostsByResourceGroupAsync(subscriptionId, allowedTenancyIds, ct);
            return Results.Ok(rows.Select(r => new
            {
                subscriptionId = r.SubscriptionId,
                resourceGroup  = r.ResourceGroup,
                total          = r.Total,
                currency       = r.Currency
            }).ToList());
        })
        .WithName("GetResourceGroupLast30DayCosts")
        .WithSummary("Get total costs for each resource group over the last 30 days, sourced from daily cost history");

        // GET /api/resource-groups/cost-history
        group.MapGet("/cost-history", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            string? resourceGroup = null,
            Guid? tenancyId = null,
            int days = 60) =>
        {
            days = Math.Clamp(days, 7, 365);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var history = await repo.GetGroupedDailyCostHistoryAsync(subscriptionId, resourceGroup, tenancyId, allowedTenancyIds, days, ct);
            return Results.Ok(CostStatsCalculator.BuildResponse(history));
        })
        .WithName("GetResourceGroupCostHistory")
        .WithSummary("Get daily aggregated cost history, optionally filtered by subscription and/or resource group");

        return app;
    }
}
