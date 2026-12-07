using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Endpoints;

/// <summary>
/// Resolves the set of tenancy IDs that the current user may access within their current organisation.
/// </summary>
internal static class TenancyAccessHelper
{
    /// <summary>
    /// Returns the list of tenancy IDs the current user may access within their current organisation.
    /// Org owners see all tenancies in their org. Non-owners see only their explicitly granted tenancies.
    /// Returns an empty list if the user has no tenancy access.
    /// </summary>
    internal static async Task<IReadOnlyList<Guid>> GetAllowedTenancyIdsAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        CancellationToken ct)
    {
        if (currentUser.IsOrgOwner)
        {
            // Owners see all tenancies within their organisation only.
            var orgTenancies = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
            return orgTenancies.Select(t => t.Id).ToList();
        }

        // Non-owners see only tenancies they've been explicitly granted access to,
        // scoped to the current organisation.
        var memberships = await orgRepo.GetTenancyMembershipsForUserAsync(
            currentUser.UserId, currentUser.OrganisationId, ct);
        return memberships.Select(m => m.TenancyId).ToList();
    }

    /// <summary>
    /// Returns true if the given tenancy belongs to the current user's organisation.
    /// This is the organisation boundary check: it must pass before any role-based
    /// short-circuit (including org owner) is applied, otherwise an owner of one
    /// organisation would be granted access to another organisation's tenancies.
    /// </summary>
    internal static async Task<bool> IsTenancyInCurrentOrgAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        var orgTenancies = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
        return orgTenancies.Any(t => t.Id == tenancyId);
    }
}
