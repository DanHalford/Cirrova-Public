using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class RecommendationEndpoints
{
    public static IEndpointRouteBuilder MapRecommendationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/recommendations")
            .WithTags("Recommendations")
            .RequireAuthorization();

        // POST /api/recommendations/evaluate
        group.MapPost("/evaluate", async (
            IRecommendationEvaluator evaluator,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Problem("Insights are not available while your subscription is expired.", statusCode: 402);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var subscriptions = await tenancyRepo.GetSubscriptionsAsync(allowedTenancyIds, ct);
            var subscriptionIds = subscriptions.Select(s => s.SubscriptionId).ToList();

            if (subscriptionIds.Count == 0)
                return Results.Ok(new { message = "No subscriptions available to evaluate." });

            await evaluator.EvaluateAsync(subscriptionIds, currentUser.OrganisationId, ct);
            return Results.Ok(new { message = $"Evaluation complete for {subscriptionIds.Count} subscription(s)." });
        })
        .WithName("EvaluateRecommendations")
        .WithSummary("Re-evaluate cost-reduction recommendations for all accessible subscriptions, independently of a snapshot run");

        // GET /api/recommendations
        group.MapGet("/", async (
            IRecommendationRepository repo,
            IResourceRepository resourceRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 50,
            RecommendationCategory? category = null,
            RecommendationSeverity? severity = null,
            string? subscriptionId = null,
            Guid? tenancyId = null,
            bool includeDismissed = false,
            string? sortBy = null,
            bool sortDesc = true,
            string? resourceArmId = null) =>
        {
            take = Math.Clamp(take, 1, 200);
            skip = Math.Max(0, skip);

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Problem("Insights are not available while your subscription is expired.", statusCode: 402);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var filter = new RecommendationFilter(category, severity, subscriptionId, tenancyId, includeDismissed, allowedTenancyIds, sortBy, sortDesc, resourceArmId);
            var (items, total) = await repo.GetFilteredAsync(filter, skip, take, ct);

            // Resolve ARM resource IDs → stable DB GUIDs so the UI can link to /resources/{id}
            var armIds = items.Select(r => r.ResourceArmId).Distinct();
            var armToGuid = await resourceRepo.GetIdsByArmIdsAsync(armIds, ct);

            var enriched = items.Select(r => new
            {
                r.Id,
                r.ResourceArmId,
                ResourceId = armToGuid.TryGetValue(r.ResourceArmId, out var rid) ? rid : (Guid?)null,
                r.ResourceName,
                r.ResourceType,
                r.ResourceGroup,
                r.SubscriptionId,
                r.SubscriptionName,
                r.Category,
                r.Severity,
                r.EstimatedMonthlySaving,
                r.Currency,
                r.Detail,
                r.DetectedAt,
                r.DismissedAt,
                r.ActionTaken,
                r.SnoozedUntil,
            });

            return Results.Ok(new
            {
                skip,
                take,
                total,
                items = enriched,
            });
        })
        .WithName("GetRecommendations")
        .WithSummary("Get cost-reduction recommendations with optional filtering and pagination");

        // GET /api/recommendations/summary
        group.MapGet("/summary", async (
            IRecommendationRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            Guid? tenancyId = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var filter = new RecommendationFilter(SubscriptionId: subscriptionId, TenancyId: tenancyId, AllowedTenancyIds: allowedTenancyIds);
            var summaries = await repo.GetCategorySummariesAsync(filter, ct);
            return Results.Ok(summaries);
        })
        .WithName("GetRecommendationSummary")
        .WithSummary("Get per-category count and total estimated saving for active recommendations");

        // POST /api/recommendations/{id}/action
        group.MapPost("/{id:guid}/action", async (
            Guid id,
            RecommendationActionRequest request,
            IRecommendationRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (request.Action == RecommendationActionType.Snoozed && (request.SnoozeDays is null or <= 0))
                return Results.BadRequest("SnoozeDays must be a positive integer when action is Snoozed.");

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var ok = await repo.ApplyActionAsync(id, request.Action, request.SnoozeDays, allowedTenancyIds, ct);
            if (ok) auditLogger.InsightActionTaken(id, request.Action.ToString(), currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("ApplyRecommendationAction")
        .WithSummary("Apply a user action (dismiss / snooze) to a recommendation");

        return app;
    }
}

/// <summary>Request body for the recommendation action endpoint.</summary>
public record RecommendationActionRequest(RecommendationActionType Action, int? SnoozeDays);
