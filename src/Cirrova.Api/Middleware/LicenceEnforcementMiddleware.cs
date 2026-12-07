using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Microsoft.Extensions.Caching.Memory;

namespace Cirrova.Api.Middleware;

/// <summary>
/// Blocks all requests from organisations whose licence grace period has ended.
/// Returns 402 Payment Required. Runs after authentication so the current user is available.
///
/// Skipped for: unauthenticated requests, platform admins, auth endpoints,
/// platform admin endpoints, and the licence status endpoint (so the UI can always
/// show the user why they're locked out).
///
/// Enforcement level is cached per org for 5 minutes to avoid a DB hit on every request.
/// </summary>
public sealed class LicenceEnforcementMiddleware(RequestDelegate next)
{
    private static readonly string[] BypassPrefixes =
    [
        "/api/auth/",
        "/api/admin/",
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        var currentUser = context.RequestServices.GetRequiredService<ICurrentUser>();

        if (!currentUser.IsAuthenticated || currentUser.IsPlatformAdmin ||
            context.User.HasClaim("platform_key", "true"))
        {
            await next(context);
            return;
        }

        // Always allow the licence status endpoint so the UI can show the lockout reason.
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.EndsWith("/licence", StringComparison.OrdinalIgnoreCase) ||
            BypassPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        var level = await GetEnforcementLevelAsync(context, currentUser.OrganisationId);

        if (level == LicenceEnforcementLevel.Locked)
        {
            context.Response.StatusCode  = StatusCodes.Status402PaymentRequired;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                error = "Your access has expired and your grace period has ended. " +
                        "Please renew your subscription to restore access."
            });
            return;
        }

        await next(context);
    }

    private static async Task<LicenceEnforcementLevel> GetEnforcementLevelAsync(
        HttpContext context, Guid organisationId)
    {
        var cache    = context.RequestServices.GetRequiredService<IMemoryCache>();
        var cacheKey = $"licence-enforcement:{organisationId}";

        if (cache.TryGetValue(cacheKey, out LicenceEnforcementLevel cached))
            return cached;

        var orgRepo = context.RequestServices.GetRequiredService<IOrganisationRepository>();
        var org     = await orgRepo.GetByIdAsync(organisationId);
        var level   = org is null
            ? LicenceEnforcementLevel.Locked
            : OrgLicenceEntitlements.GetEnforcementLevel(org);

        cache.Set(cacheKey, level, TimeSpan.FromMinutes(5));
        return level;
    }
}
