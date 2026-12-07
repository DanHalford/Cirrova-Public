using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface IOrganisationRepository
{
    Task<IReadOnlyList<Organisation>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<int> CountAsync(CancellationToken cancellationToken = default);
    Task<Organisation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Organisation?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<bool> AnyExistsAsync(CancellationToken cancellationToken = default);
    Task<Organisation> CreateAsync(Organisation organisation, CancellationToken cancellationToken = default);
    Task UpdateAsync(Organisation organisation, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<OrganisationMembership?> GetMembershipAsync(Guid userId, Guid organisationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganisationMembership>> GetMembersAsync(Guid organisationId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OrganisationMembership>> GetMembershipsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddMemberAsync(OrganisationMembership membership, CancellationToken cancellationToken = default);
    Task RemoveMemberAsync(Guid userId, Guid organisationId, CancellationToken cancellationToken = default);
    Task UpdateMemberIsOwnerAsync(Guid userId, Guid organisationId, bool isOwner, CancellationToken cancellationToken = default);
    /// <summary>
    /// Returns the tenancy memberships for a user. When <paramref name="organisationId"/> is provided,
    /// only memberships for tenancies belonging to that organisation are returned.
    /// </summary>
    Task<IReadOnlyList<TenancyMembership>> GetTenancyMembershipsForUserAsync(Guid userId, Guid? organisationId = null, CancellationToken cancellationToken = default);
    Task<TenancyMembership?> GetTenancyMembershipAsync(Guid userId, Guid tenancyId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TenancyMembership>> GetTenancyMembersAsync(Guid tenancyId, CancellationToken cancellationToken = default);
    Task UpsertTenancyMembershipAsync(TenancyMembership membership, CancellationToken cancellationToken = default);
    Task RevokeTenancyMembershipAsync(Guid userId, Guid tenancyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AzureTenancy>> GetTenanciesForOrgAsync(Guid organisationId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns true if the user holds Admin or Editor role on every tenancy in the organisation.
    /// Used to determine whether a non-owner user may create or manage org-wide tag collection budgets.
    /// </summary>
    Task<bool> IsUserAdminOrEditorOnAllTenanciesAsync(Guid userId, Guid organisationId, CancellationToken cancellationToken = default);

    // Logo
    Task<(byte[] Data, string MediaType)?> GetLogoAsync(Guid organisationId, CancellationToken cancellationToken = default);
    Task UpdateLogoAsync(Guid organisationId, byte[] data, string mediaType, CancellationToken cancellationToken = default);
    Task ClearLogoAsync(Guid organisationId, CancellationToken cancellationToken = default);

    // SSO configuration
    Task<OrganisationSsoConfig?> GetSsoConfigAsync(Guid organisationId, CancellationToken cancellationToken = default);
    /// <summary>Returns the SSO config whose registered Entra tenant ID matches <paramref name="tenantId"/>.</summary>
    Task<OrganisationSsoConfig?> GetSsoConfigByTenantIdAsync(string tenantId, CancellationToken cancellationToken = default);
    /// <summary>Returns the first SSO config for any organisation the user is a member of.</summary>
    Task<OrganisationSsoConfig?> GetSsoConfigForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task UpsertSsoConfigAsync(OrganisationSsoConfig config, CancellationToken cancellationToken = default);
    Task DeleteSsoConfigAsync(Guid organisationId, CancellationToken cancellationToken = default);
}
