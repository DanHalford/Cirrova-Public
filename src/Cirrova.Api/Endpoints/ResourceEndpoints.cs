using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Responses;
using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class ResourceEndpoints
{
    public static IEndpointRouteBuilder MapResourceEndpoints(this IEndpointRouteBuilder app)
    {
        var resourceGroup = app.MapGroup("/api/resources")
            .WithTags("Resources")
            .RequireAuthorization();

        // GET /api/resources
        resourceGroup.MapGet("/", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 100,
            string? subscriptionId = null,
            string? resourceGroup = null,
            string? resourceType = null,
            string? location = null,
            string? search = null,
            decimal? minMonthlyCost = null,
            decimal? maxMonthlyCost = null,
            string sortBy = "resourcetype",
            string sortDir = "asc",
            Guid? tenancyId = null,
            bool untaggedOnly = false,
            string? tagKey = null,
            string? tagValue = null,
            bool newOnly = false,
            bool expired = false,
            int? expiringWithinDays = null,
            string? expireBefore = null) =>
        {
            take = Math.Clamp(take, 1, 500);
            skip = Math.Max(0, skip);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new { skip, take, total = 0, items = new List<object>() });

            var filter = new ResourceFilter(
                subscriptionId,
                resourceGroup,
                resourceType,
                location,
                search,
                minMonthlyCost,
                maxMonthlyCost,
                sortBy,
                sortDir,
                tenancyId,
                untaggedOnly,
                tagKey,
                tagValue,
                newOnly,
                ExpiredOnly: expired,
                ExpiringWithinDays: expiringWithinDays,
                ExpireBefore: expireBefore is not null && DateTime.TryParse(expireBefore, out var eb) ? eb.ToUniversalTime() : null,
                AllowedTenancyIds: allowedTenancyIds);

            var (items, total) = await repo.GetFilteredWithCostsAsync(filter, skip, take, ct);

            return Results.Ok(new
            {
                skip,
                take,
                total,
                items = items.Select(r => r.ToResponse()).ToList()
            });
        })
        .WithName("GetResources")
        .WithSummary("Get resources with optional filtering, sorting and pagination. Returns total count for page navigation.");

        // GET /api/resources/{id}
        resourceGroup.MapGet("/{id}", async (
            string id,
            IResourceRepository repo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            ResourceWithCost? result = Guid.TryParse(id, out var guid)
                ? await repo.GetByIdAsync(guid, ct)
                : await repo.GetByArmResourceIdAsync(id, ct);

            if (result is null)
                return Results.NotFound();

            // Org owners are not exempt: GetAllowedTenancyIdsAsync is already scoped to the
            // caller's own organisation, so it is the only thing that enforces the org boundary.
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.NotFound();

            var allowedSubs = await tenancyRepo.GetSubscriptionsAsync(allowedTenancyIds, ct);
            if (!allowedSubs.Any(s => s.SubscriptionId == result.Resource.SubscriptionId))
                return Results.NotFound();

            return Results.Ok(result.ToResponse());
        })
        .WithName("GetResourceById")
        .WithSummary("Get a single resource by internal GUID or normalised ARM resource ID");

        // GET /api/resources/metrics/available?armResourceId=...
        resourceGroup.MapGet("/metrics/available", async (
            IResourceMetricDataPointRepository repo,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? armResourceId = null) =>
        {
            if (string.IsNullOrWhiteSpace(armResourceId))
                return Results.BadRequest("armResourceId query parameter is required.");

            if (!await CanAccessArmResourceAsync(armResourceId, currentUser, orgRepo, resourceRepo, tenancyRepo, ct))
                return Results.NotFound();

            var metrics = await repo.GetAvailableMetricsAsync(armResourceId, ct);
            return Results.Ok(metrics);
        })
        .WithName("GetAvailableMetrics")
        .WithSummary("Get the list of metric names for which data exists for a specific resource");

        // GET /api/resources/metrics?armResourceId=...&metric=...&maxDays=...
        resourceGroup.MapGet("/metrics", async (
            IResourceMetricDataPointRepository repo,
            IResourceRepository resourceRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? armResourceId = null,
            string? metric = null,
            int maxDays = 1) =>
        {
            if (string.IsNullOrWhiteSpace(armResourceId))
                return Results.BadRequest("armResourceId query parameter is required.");
            if (string.IsNullOrWhiteSpace(metric))
                return Results.BadRequest("metric query parameter is required.");

            if (!await CanAccessArmResourceAsync(armResourceId, currentUser, orgRepo, resourceRepo, tenancyRepo, ct))
                return Results.NotFound();

            maxDays = Math.Clamp(maxDays, 1, 90);
            var points = await repo.GetSeriesAsync(armResourceId, metric, maxDays, ct);
            return Results.Ok(new { metric, points });
        })
        .WithName("GetResourceMetrics")
        .WithSummary("Get time-series metric data points for a specific resource and metric name");

        // GET /api/resources/cost-history?armResourceId=...
        resourceGroup.MapGet("/cost-history", async (
            IResourceRepository repo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? armResourceId = null,
            int maxDays = 90) =>
        {
            if (string.IsNullOrWhiteSpace(armResourceId))
                return Results.BadRequest("armResourceId query parameter is required.");

            if (!await CanAccessArmResourceAsync(armResourceId, currentUser, orgRepo, repo, tenancyRepo, ct))
                return Results.NotFound();

            var history = await repo.GetCostHistoryAsync(armResourceId, maxDays, ct);
            return Results.Ok(CostStatsCalculator.BuildResponse(history));
        })
        .WithName("GetCostHistory")
        .WithSummary("Get daily cost history for a specific resource");

        // GET /api/resources/count-history
        resourceGroup.MapGet("/count-history", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            string? resourceGroup = null,
            Guid? tenancyId = null,
            int days = 8) =>
        {
            days = Math.Clamp(days, 1, 90);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new List<object>());

            var history = await repo.GetResourceCountHistoryAsync(subscriptionId, resourceGroup, tenancyId, allowedTenancyIds, days, ct);
            return Results.Ok(history.Select(h => new { date = h.Date.ToString("yyyy-MM-dd"), count = h.Count }).ToList());
        })
        .WithName("GetResourceCountHistory")
        .WithSummary("Get per-day distinct resource counts for sparkline and delta display on dashboards");

        // GET /api/resource-types
        app.MapGroup("/api/resource-types")
            .WithTags("Resources")
            .RequireAuthorization()
            .MapGet("/", async (
                IResourceRepository repo,
                ICurrentUser currentUser,
                IOrganisationRepository orgRepo,
                CancellationToken ct,
                Guid? tenancyId = null) =>
            {
                var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
                if (allowedTenancyIds.Count == 0)
                    return Results.Ok(new List<object>());

                var summaries = await repo.GetResourceTypeSummariesAsync(tenancyId, allowedTenancyIds, ct);

                var response = summaries
                    .Select(t => new ResourceTypeSummaryResponse
                    {
                        ArmResourceType      = t.ArmResourceType,
                        ResourceTypeFriendly = t.ResourceTypeFriendly,
                        Count                = t.Count,
                        TotalMonthlyCost     = t.TotalMonthlyCost,
                        Currency             = t.Currency
                    })
                    .ToList();

                return Results.Ok(response);
            })
            .WithName("GetResourceTypes")
            .WithSummary("Get resource type summary across all collected resources");

        // GET /api/resource-tags
        app.MapGroup("/api/resource-tags")
            .WithTags("Resources")
            .RequireAuthorization()
            .MapGet("/", async (
                IResourceRepository repo,
                ICurrentUser currentUser,
                IOrganisationRepository orgRepo,
                CancellationToken ct,
                Guid? tenancyId = null) =>
            {
                var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
                if (allowedTenancyIds.Count == 0)
                    return Results.Ok(new Dictionary<string, List<string>>());

                var tags = await repo.GetDistinctTagsAsync(tenancyId, allowedTenancyIds, ct);
                return Results.Ok(tags);
            })
            .WithName("GetResourceTags")
            .WithSummary("Get all distinct tag keys and their values across collected resources");

        return app;
    }

    // Checks whether the given ARM resource ID belongs to a subscription the current user can access.
    private static async Task<bool> CanAccessArmResourceAsync(
        string armResourceId,
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        IResourceRepository resourceRepo,
        ITenancyRepository tenancyRepo,
        CancellationToken ct)
    {
        var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
        if (allowedTenancyIds.Count == 0) return false;

        var resource = await resourceRepo.GetByArmResourceIdAsync(armResourceId, ct);
        if (resource is null) return false;

        var allowedSubs = await tenancyRepo.GetSubscriptionsAsync(allowedTenancyIds, ct);
        return allowedSubs.Any(s => s.SubscriptionId == resource.Resource.SubscriptionId);
    }
}
