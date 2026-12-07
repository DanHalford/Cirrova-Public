using Cirrova.Api.Mapping;
using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class SubscriptionEndpoints
{
    public static IEndpointRouteBuilder MapSubscriptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/subscriptions")
            .WithTags("Subscriptions")
            .RequireAuthorization();

        // GET /api/subscriptions
        group.MapGet("/", async (
            ITenancyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var subscriptions = await repo.GetSubscriptionsAsync(allowedTenancyIds, ct);
            return Results.Ok(subscriptions.Select(s => s.ToResponse()).ToList());
        })
        .WithName("GetSubscriptions")
        .WithSummary("List all known Azure subscriptions across all tenancies");

        // GET /api/subscriptions/{subscriptionId}/resources
        group.MapGet("/{subscriptionId}/resources", async (
            string subscriptionId,
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 100,
            string? resourceGroup = null,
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
                return Results.Ok(new { subscriptionId, skip, take, total = 0, items = new List<object>() });

            var filter = new ResourceFilter(
                SubscriptionId: subscriptionId,
                ResourceGroup: resourceGroup,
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
                subscriptionId,
                skip,
                take,
                total,
                items = items.Select(r => r.ToResponse()).ToList()
            });
        })
        .WithName("GetResourcesBySubscription")
        .WithSummary("Get resources for a specific subscription, with optional filtering, sorting and pagination");

        // GET /api/subscriptions/last30day-costs
        group.MapGet("/last30day-costs", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var rows = await repo.GetLast30DayCostsBySubscriptionAsync(allowedTenancyIds, ct);
            return Results.Ok(rows.Select(r => new
            {
                subscriptionId = r.SubscriptionId,
                total          = r.Total,
                currency       = r.Currency
            }).ToList());
        })
        .WithName("GetSubscriptionLast30DayCosts")
        .WithSummary("Get total costs for each subscription over the last 30 days, sourced from daily cost history");

        // GET /api/subscriptions/cost-history
        group.MapGet("/cost-history", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            Guid? tenancyId = null,
            int days = 60) =>
        {
            days = Math.Clamp(days, 7, 365);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var history = await repo.GetGroupedDailyCostHistoryAsync(subscriptionId, null, tenancyId, allowedTenancyIds, days, ct);
            return Results.Ok(CostStatsCalculator.BuildResponse(history));
        })
        .WithName("GetSubscriptionCostHistory")
        .WithSummary("Get daily aggregated cost history, optionally scoped to a single subscription");

        return app;
    }
}
