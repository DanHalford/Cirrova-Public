using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicInsightEndpoints
{
    internal static IEndpointRouteBuilder MapPublicInsightEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/insights
        v1.MapGet("/insights", async (
            IRecommendationRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            RecommendationCategory? category = null,
            RecommendationSeverity? severity = null,
            Guid? tenancyId = null,
            bool includeDismissed = false,
            int page = 1,
            int pageSize = 50) =>
        {
            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);
            var skip = (page - 1) * pageSize;

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var filter = new RecommendationFilter(
                Category:          category,
                Severity:          severity,
                TenancyId:         tenancyId.HasValue && allowedTenancyIds.Contains(tenancyId.Value) ? tenancyId : null,
                IncludeDismissed:  includeDismissed,
                AllowedTenancyIds: allowedTenancyIds);

            var (items, total) = await repo.GetFilteredAsync(filter, skip, pageSize, ct);
            var data = items.Select(ProjectInsight).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListInsights")
        .WithSummary("List insights (cost reduction recommendations) across all accessible tenancies.");

        // GET /api/public/v1/insights/{insightId}
        v1.MapGet("/insights/{insightId:guid}", async (
            Guid insightId,
            IRecommendationRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var filter = new RecommendationFilter(AllowedTenancyIds: allowedTenancyIds);

            // Retrieve a large page and find by ID (repository does not expose GetByIdAsync)
            var (items, _) = await repo.GetFilteredAsync(filter, skip: 0, take: 1000, ct);
            var insight = items.FirstOrDefault(r => r.Id == insightId);

            return insight is null ? Results.NotFound() : Results.Ok(ProjectInsight(insight));
        })
        .WithName("PublicGetInsight")
        .WithSummary("Get insight by id.");

        // PATCH /api/public/v1/insights/{insightId}
        v1.MapPatch("/insights/{insightId:guid}", async (
            Guid insightId,
            PatchInsightRequest request,
            IRecommendationRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var ok = await repo.ApplyActionAsync(insightId, request.Action, request.SnoozeDays, allowedTenancyIds, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("PublicUpdateInsightStatus")
        .WithSummary("Update insight status. Actions: NotRelevant, AcceptedRisk, Implemented, FalsePositive, Snoozed (requires snoozeDays).");

        return v1;
    }

    private static object ProjectInsight(Cirrova.Core.Models.Recommendation r) => new
    {
        r.Id,
        r.ResourceArmId,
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
    };

    public record PatchInsightRequest(RecommendationActionType Action, int? SnoozeDays = null);
}
