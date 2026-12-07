using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicOrganisationEndpoints
{
    internal static IEndpointRouteBuilder MapPublicOrganisationEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/organisation
        v1.MapGet("/organisation", async (
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Json(new { error = "Organisation not found." }, statusCode: 500);

            var tenancies = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);

            return Results.Ok(new
            {
                id            = org.Id,
                name          = org.Name,
                tenancyCount  = tenancies.Count,
            });
        })
        .WithName("PublicGetOrganisation")
        .WithSummary("Returns the authenticated organisation's name and tenancy count.");

        return v1;
    }
}
