using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Endpoints;

public static class LicenceEndpoints
{
    public static IEndpointRouteBuilder MapLicenceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/licence")
            .WithTags("Admin")
            .RequireAuthorization("PlatformAdmin");

        // GET /api/admin/licence
        // Returns the current platform licence status and claims.
        group.MapGet("/", (ILicenceService licence) =>
        {
            var claims = licence.Claims;
            return Results.Ok(new
            {
                status           = licence.Status.ToString(),
                licenceSource    = licence.LicenceSource,
                isKeyVaultSource = licence.IsKeyVaultSource,
                licenceId        = claims?.LicenceId,
                licensedTo       = claims?.LicensedTo,
                issuedAt         = claims?.IssuedAt,
                expiresAt        = claims?.ExpiresAt,
                maxResources     = claims?.MaxResources,   // null = unlimited
                maxTenancies     = claims?.MaxTenancies,   // null = unlimited
                isMultiOrg       = claims?.IsMultiOrg,
                isWhiteLabel     = claims?.IsWhiteLabel,
            });
        });

        return app;
    }
}
