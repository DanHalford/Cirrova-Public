using Cirrova.Core.Helpers;
using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Endpoints;

public static class CostEndpoints
{
    public static IEndpointRouteBuilder MapCostEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/costs")
            .WithTags("Costs")
            .RequireAuthorization();

        // GET /api/costs/breakdown?from=...&to=...&tenancyId=...&subscriptionId=...&resourceGroup=...&tagKey=...&tagValue=...
        group.MapGet("/breakdown", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? from = null,
            string? to = null,
            Guid? tenancyId = null,
            string? subscriptionId = null,
            string? resourceGroup = null,
            string? tagKey = null,
            string? tagValue = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new { totalCost = 0, bySubscription = Array.Empty<object>(), byResourceGroup = Array.Empty<object>(), byResourceType = Array.Empty<object>(), byResource = Array.Empty<object>() });

            var fromDate = DateOnly.TryParse(from, out var fd) ? fd : DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var toDate   = DateOnly.TryParse(to, out var td)   ? td : fromDate;

            if (toDate < fromDate) toDate = fromDate;

            var breakdown = await repo.GetCostBreakdownAsync(
                fromDate, toDate, tenancyId, allowedTenancyIds, subscriptionId, resourceGroup, tagKey, tagValue, ct);

            return Results.Ok(new
            {
                from            = breakdown.From.ToString("yyyy-MM-dd"),
                to              = breakdown.To.ToString("yyyy-MM-dd"),
                totalCost       = breakdown.TotalCost,
                currency        = breakdown.Currency,
                bySubscription  = breakdown.BySubscription.Select(x => new { x.Label, x.Id, x.Cost, x.Currency }),
                byResourceGroup = breakdown.ByResourceGroup.Select(x => new { x.Label, x.Id, x.Cost, x.Currency }),
                byResourceType  = breakdown.ByResourceType.Select(x => new { x.Label, x.Id, x.Cost, x.Currency }),
                byResource      = breakdown.ByResource.Select(x => new { x.Label, x.Id, x.Cost, x.Currency })
            });
        })
        .WithName("GetCostBreakdown")
        .WithSummary("Get cost breakdown by subscription, resource group, resource type, and individual resource for a date range");

        // GET /api/costs/grouped-history?groupBy=tenancy|subscription|resourceGroup|costCentre&tenancyId=...&subscriptionId=...&resourceGroup=...&days=...&tagKey=...
        group.MapGet("/grouped-history", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string groupBy = "subscription",
            Guid? tenancyId = null,
            string? subscriptionId = null,
            string? resourceGroup = null,
            int days = 60,
            string? tagKey = null) =>
        {
            if (groupBy is not ("tenancy" or "subscription" or "resourceGroup" or "resourceType" or "costCentre"))
                return Results.BadRequest(new { error = "groupBy must be one of: tenancy, subscription, resourceGroup, resourceType, costCentre" });

            if (groupBy == "costCentre" && string.IsNullOrWhiteSpace(tagKey))
                return Results.BadRequest(new { error = "tagKey is required when groupBy is costCentre" });

            days = Math.Clamp(days, 1, 365);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(new { points = Array.Empty<object>() });

            var points = await repo.GetGroupedCostHistoryAsync(
                groupBy, subscriptionId, resourceGroup, tenancyId, allowedTenancyIds, days, tagKey, ct);

            return Results.Ok(new
            {
                points = points.Select(p => new
                {
                    date      = p.Date.ToString("yyyy-MM-dd"),
                    groupId   = p.GroupId,
                    groupName = p.GroupName,
                    cost      = p.Cost,
                    currency  = p.Currency
                })
            });
        })
        .WithName("GetGroupedCostHistory")
        .WithSummary("Get daily cost history grouped by tenancy, subscription, or resource group");

        // GET /api/costs/centres?tagKey=CostCentre&from=...&to=...&tenancyId=...
        group.MapGet("/centres", async (
            IResourceRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? tagKey = null,
            string? from = null,
            string? to = null,
            Guid? tenancyId = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (allowedTenancyIds.Count == 0)
                return Results.Ok(Array.Empty<object>());

            if (string.IsNullOrWhiteSpace(tagKey))
                return Results.BadRequest("tagKey is required");

            var toDate   = DateOnly.TryParse(to, out var td)   ? td : DateOnly.FromDateTime(DateTime.UtcNow.Date);
            var fromDate = DateOnly.TryParse(from, out var fd)  ? fd : toDate.AddDays(-29);

            if (toDate < fromDate) toDate = fromDate;

            var summaries = await repo.GetCostCentreBreakdownAsync(tagKey, fromDate, toDate, tenancyId, allowedTenancyIds, ct);

            return Results.Ok(summaries.Select(s => new
            {
                tagValue      = s.TagValue,
                resourceCount = s.ResourceCount,
                totalCost     = s.TotalCost,
                currency      = s.Currency
            }));
        })
        .WithName("GetCostCentres")
        .WithSummary("Get cost totals grouped by a tag key's distinct values (cost centres)");

        return app;
    }
}
