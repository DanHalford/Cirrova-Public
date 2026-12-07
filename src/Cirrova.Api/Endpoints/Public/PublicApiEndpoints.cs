using Cirrova.Api.Extensions;

namespace Cirrova.Api.Endpoints.Public;

public static class PublicApiEndpoints
{
    public static IEndpointRouteBuilder MapPublicApiV1Endpoints(this IEndpointRouteBuilder app)
    {
        var v1 = app.MapGroup("/api/public/v1")
            .WithTags("PublicApi")
            .RequireAuthorization("PublicApi")
            .RequireRateLimiting(RateLimitingExtensions.PublicApiPolicy);

        v1.MapPublicOrganisationEndpoints();
        v1.MapPublicTenancyEndpoints();
        v1.MapPublicEventEndpoints();
        v1.MapPublicResourceEndpoints();
        v1.MapPublicTagEndpoints();
        v1.MapPublicAnomalyEndpoints();
        v1.MapPublicInsightEndpoints();
        v1.MapPublicReportEndpoints();
        v1.MapPublicUserEndpoints();

        return app;
    }
}
