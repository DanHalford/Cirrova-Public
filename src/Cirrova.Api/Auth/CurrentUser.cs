using System.Security.Claims;
using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Http;

namespace Cirrova.Api.Auth;

public class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public Guid UserId => Guid.TryParse(
        Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;

    public Guid OrganisationId => Guid.TryParse(
        Principal?.FindFirstValue("org_id"), out var id) ? id : Guid.Empty;

    public bool IsOrgOwner =>
        string.Equals(
            Principal?.FindFirstValue("org_owner"), "true", StringComparison.OrdinalIgnoreCase);

    public bool IsPlatformAdmin =>
        string.Equals(
            Principal?.FindFirstValue("platform_admin"), "true", StringComparison.OrdinalIgnoreCase);
}
