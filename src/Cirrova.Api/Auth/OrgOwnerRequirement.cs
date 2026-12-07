using System.Security.Claims;
using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;

namespace Cirrova.Api.Auth;

/// <summary>
/// Requires the caller to be an owner of the organisation named in their token, checked
/// against the database on every request. The <c>org_owner</c> claim alone is not enough:
/// an owner who has since been demoted or removed would otherwise keep install-wide admin
/// access until their token expired.
/// </summary>
public sealed class OrgOwnerRequirement : IAuthorizationRequirement;

public sealed class OrgOwnerAuthorizationHandler(IOrganisationRepository orgRepo)
    : AuthorizationHandler<OrgOwnerRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, OrgOwnerRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) ||
            !Guid.TryParse(context.User.FindFirstValue("org_id"), out var orgId))
            return;

        var membership = await orgRepo.GetMembershipAsync(userId, orgId);
        if (membership is { IsOwner: true })
            context.Succeed(requirement);
    }
}
