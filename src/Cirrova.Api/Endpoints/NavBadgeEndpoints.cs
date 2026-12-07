using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

/// <summary>
/// Counts backing the sidebar nav badges. The nav renders on every page, so this is a
/// single endpoint returning every badge at once rather than one call per item.
/// </summary>
public static class NavBadgeEndpoints
{
    public static IEndpointRouteBuilder MapNavBadgeEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/nav")
            .WithTags("Navigation")
            .RequireAuthorization();

        // GET /api/nav/badge-counts
        group.MapGet("/badge-counts", async (
            ICostAnomalyRepository anomalyRepo,
            IRecommendationRepository recommendationRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);

            // Nav chrome must never fail the page. An expired licence hides both items
            // anyway, so report zeros rather than an error the layout has to handle.
            if (org is null || OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Ok(new { anomalies = 0, insights = 0 });

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var anomalies = await anomalyRepo.GetUnacknowledgedCountAsync(
                new CostAnomalyFilter(AllowedTenancyIds: allowedTenancyIds), ct);

            var insights = await recommendationRepo.GetActiveCountAsync(
                new RecommendationFilter(AllowedTenancyIds: allowedTenancyIds), ct);

            return Results.Ok(new { anomalies, insights });
        })
        .WithName("GetNavBadgeCounts")
        .WithSummary("Counts of unacknowledged anomalies and active insights for the sidebar badges.");

        return app;
    }
}
