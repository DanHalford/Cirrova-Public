using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class OrganisationRepository(CirrovaDbContext dbContext) : IOrganisationRepository
{
    public async Task<IReadOnlyList<Organisation>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .AsNoTracking()
            .OrderBy(o => o.Name)
            .ToListAsync(cancellationToken);

    public async Task<Organisation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .AsNoTracking()
            .Include(o => o.Members)
                .ThenInclude(m => m.User)
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<Organisation?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.Slug == slug, cancellationToken);

    public async Task<bool> AnyExistsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Organisations.AnyAsync(cancellationToken);

    public async Task<int> CountAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Organisations.CountAsync(cancellationToken);

    public async Task<Organisation> CreateAsync(Organisation organisation, CancellationToken cancellationToken = default)
    {
        dbContext.Organisations.Add(organisation);
        await dbContext.SaveChangesAsync(cancellationToken);
        return organisation;
    }

    public async Task UpdateAsync(Organisation organisation, CancellationToken cancellationToken = default)
    {
        dbContext.Organisations.Update(organisation);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .Where(o => o.Id == id)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<OrganisationMembership?> GetMembershipAsync(
        Guid userId,
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationMemberships
            .AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.UserId == userId && m.OrganisationId == organisationId,
                cancellationToken);

    public async Task<IReadOnlyList<OrganisationMembership>> GetMembersAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationMemberships
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.OrganisationId == organisationId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OrganisationMembership>> GetMembershipsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationMemberships
            .AsNoTracking()
            .Include(m => m.Organisation)
            .Where(m => m.UserId == userId)
            .ToListAsync(cancellationToken);

    public async Task AddMemberAsync(OrganisationMembership membership, CancellationToken cancellationToken = default)
    {
        dbContext.OrganisationMemberships.Add(membership);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveMemberAsync(Guid userId, Guid organisationId, CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationMemberships
            .Where(m => m.UserId == userId && m.OrganisationId == organisationId)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task UpdateMemberIsOwnerAsync(Guid userId, Guid organisationId, bool isOwner, CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationMemberships
            .Where(m => m.UserId == userId && m.OrganisationId == organisationId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(m => m.IsOwner, isOwner),
                cancellationToken);

    public async Task<IReadOnlyList<TenancyMembership>> GetTenancyMembershipsForUserAsync(
        Guid userId,
        Guid? organisationId = null,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.TenancyMemberships
            .AsNoTracking()
            .Include(m => m.Tenancy)
            .Where(m => m.UserId == userId);

        if (organisationId.HasValue)
            query = query.Where(m => m.Tenancy.OrganisationId == organisationId.Value);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<TenancyMembership?> GetTenancyMembershipAsync(
        Guid userId,
        Guid tenancyId,
        CancellationToken cancellationToken = default) =>
        await dbContext.TenancyMemberships
            .AsNoTracking()
            .FirstOrDefaultAsync(
                m => m.UserId == userId && m.TenancyId == tenancyId,
                cancellationToken);

    public async Task<IReadOnlyList<TenancyMembership>> GetTenancyMembersAsync(
        Guid tenancyId,
        CancellationToken cancellationToken = default) =>
        await dbContext.TenancyMemberships
            .AsNoTracking()
            .Include(m => m.User)
            .Where(m => m.TenancyId == tenancyId)
            .OrderBy(m => m.User.DisplayName)
            .ToListAsync(cancellationToken);

    public async Task UpsertTenancyMembershipAsync(
        TenancyMembership membership,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.TenancyMemberships
            .FirstOrDefaultAsync(
                m => m.UserId == membership.UserId && m.TenancyId == membership.TenancyId,
                cancellationToken);

        if (existing is null)
            dbContext.TenancyMemberships.Add(membership);
        else
            existing.Role = membership.Role;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AzureTenancy>> GetTenanciesForOrgAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.AzureTenancies
            .AsNoTracking()
            .Where(t => t.OrganisationId == organisationId)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);

    public async Task<bool> IsUserAdminOrEditorOnAllTenanciesAsync(
        Guid userId,
        Guid organisationId,
        CancellationToken cancellationToken = default)
    {
        var allTenancyIds = await dbContext.AzureTenancies
            .AsNoTracking()
            .Where(t => t.OrganisationId == organisationId)
            .Select(t => t.Id)
            .ToListAsync(cancellationToken);

        if (allTenancyIds.Count == 0) return false;

        var qualifyingTenancyIds = await dbContext.TenancyMemberships
            .AsNoTracking()
            .Where(m => m.UserId == userId
                     && allTenancyIds.Contains(m.TenancyId)
                     && (m.Role == TenancyRole.Admin || m.Role == TenancyRole.Editor))
            .Select(m => m.TenancyId)
            .ToListAsync(cancellationToken);

        return allTenancyIds.All(id => qualifyingTenancyIds.Contains(id));
    }

    public async Task RevokeTenancyMembershipAsync(
        Guid userId,
        Guid tenancyId,
        CancellationToken cancellationToken = default) =>
        await dbContext.TenancyMemberships
            .Where(m => m.UserId == userId && m.TenancyId == tenancyId)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task<(byte[] Data, string MediaType)?> GetLogoAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default)
    {
        var row = await dbContext.Organisations
            .Where(o => o.Id == organisationId && o.LogoData != null)
            .Select(o => new { o.LogoData, o.LogoMediaType })
            .FirstOrDefaultAsync(cancellationToken);

        return row?.LogoData is null ? null : (row.LogoData, row.LogoMediaType ?? "application/octet-stream");
    }

    public async Task UpdateLogoAsync(
        Guid organisationId,
        byte[] data,
        string mediaType,
        CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .Where(o => o.Id == organisationId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(o => o.LogoData, data)
                       .SetProperty(o => o.LogoMediaType, mediaType),
                cancellationToken);

    public async Task ClearLogoAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Organisations
            .Where(o => o.Id == organisationId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(o => o.LogoData, (byte[]?)null)
                       .SetProperty(o => o.LogoMediaType, (string?)null),
                cancellationToken);

    public async Task<OrganisationSsoConfig?> GetSsoConfigAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationSsoConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.OrganisationId == organisationId, cancellationToken);

    public async Task<OrganisationSsoConfig?> GetSsoConfigByTenantIdAsync(
        string tenantId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationSsoConfigs
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.EntraTenantId == tenantId, cancellationToken);

    public async Task<OrganisationSsoConfig?> GetSsoConfigForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationSsoConfigs
            .AsNoTracking()
            .Where(c => dbContext.OrganisationMemberships
                .Any(m => m.UserId == userId && m.OrganisationId == c.OrganisationId))
            .FirstOrDefaultAsync(cancellationToken);

    public async Task UpsertSsoConfigAsync(
        OrganisationSsoConfig config,
        CancellationToken cancellationToken = default)
    {
        var existing = await dbContext.OrganisationSsoConfigs
            .FirstOrDefaultAsync(c => c.OrganisationId == config.OrganisationId, cancellationToken);

        if (existing is null)
            dbContext.OrganisationSsoConfigs.Add(config);
        else
        {
            existing.EntraTenantId = config.EntraTenantId;
            existing.UpdatedAt = config.UpdatedAt;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteSsoConfigAsync(
        Guid organisationId,
        CancellationToken cancellationToken = default) =>
        await dbContext.OrganisationSsoConfigs
            .Where(c => c.OrganisationId == organisationId)
            .ExecuteDeleteAsync(cancellationToken);
}
