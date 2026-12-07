using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Tagging;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Tagging;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class TagPolicyRepository(CirrovaDbContext dbContext) : ITagPolicyRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<RequiredTag>> GetRequiredTagsAsync(Guid organisationId, CancellationToken ct = default) =>
        await dbContext.RequiredTags
            .AsNoTracking()
            .Where(t => t.OrganisationId == organisationId)
            .OrderBy(t => t.SortOrder).ThenBy(t => t.Key)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<RequiredTag>> ReplaceRequiredTagsAsync(
        Guid organisationId, IReadOnlyList<(string Key, string? Description)> tags, CancellationToken ct = default)
    {
        var wanted = new List<(string Key, string? Description)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, description) in tags)
        {
            var k = key?.Trim();
            if (string.IsNullOrEmpty(k) || !seen.Add(k)) continue;
            var d = description?.Trim();
            wanted.Add((k, string.IsNullOrEmpty(d) ? null : d));
        }

        var existing = await dbContext.RequiredTags
            .Where(t => t.OrganisationId == organisationId)
            .ToListAsync(ct);
        var byKey = existing.ToDictionary(t => t.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var gone in existing.Where(t => !seen.Contains(t.Key)))
            dbContext.RequiredTags.Remove(gone);

        for (var i = 0; i < wanted.Count; i++)
        {
            var (key, description) = wanted[i];
            if (byKey.TryGetValue(key, out var row))
            {
                row.Key         = key;
                row.Description = description;
                row.SortOrder   = i;
            }
            else
            {
                dbContext.RequiredTags.Add(new RequiredTag
                {
                    Id             = Guid.NewGuid(),
                    OrganisationId = organisationId,
                    Key            = key,
                    Description    = description,
                    SortOrder      = i,
                    CreatedAt      = DateTime.UtcNow
                });
            }
        }

        await dbContext.SaveChangesAsync(ct);
        return await GetRequiredTagsAsync(organisationId, ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ResourceTypeTagSupport>> GetTypeSupportAsync(
        string? search = null, bool? supportsTags = null, CancellationToken ct = default)
    {
        var query = dbContext.ResourceTypeTagSupport.AsNoTracking().AsQueryable();

        if (supportsTags.HasValue)
            query = query.Where(t => t.SupportsTags == supportsTags.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = LikePattern.Contains(search.Trim());
            query = query.Where(t => EF.Functions.ILike(t.ArmResourceType, pattern));
        }

        return await query.OrderBy(t => t.ArmResourceType).ToListAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlySet<string>> GetNonTaggableTypesAsync(CancellationToken ct = default)
    {
        var types = await dbContext.ResourceTypeTagSupport
            .AsNoTracking()
            .Where(t => !t.SupportsTags)
            .Select(t => t.ArmResourceType)
            .ToListAsync(ct);
        return new HashSet<string>(types, StringComparer.OrdinalIgnoreCase);
    }

    /// <inheritdoc />
    public async Task<ResourceTypeTagSupport> SetOverrideAsync(
        string armResourceType, bool supportsTags, string? notes, CancellationToken ct = default)
    {
        var type = armResourceType.Trim().ToLowerInvariant();
        var row = await dbContext.ResourceTypeTagSupport.FirstOrDefaultAsync(t => t.ArmResourceType == type, ct);
        if (row is null)
        {
            row = new ResourceTypeTagSupport { ArmResourceType = type };
            dbContext.ResourceTypeTagSupport.Add(row);
        }

        row.SupportsTags = supportsTags;
        row.Source       = ResourceTypeTagSupport.SourceAdmin;
        row.Notes        = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        row.UpdatedAt    = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);
        return row;
    }

    /// <inheritdoc />
    public async Task<bool> ClearOverrideAsync(string armResourceType, CancellationToken ct = default)
    {
        var type = armResourceType.Trim().ToLowerInvariant();
        var row = await dbContext.ResourceTypeTagSupport
            .FirstOrDefaultAsync(t => t.ArmResourceType == type && t.Source == ResourceTypeTagSupport.SourceAdmin, ct);
        if (row is null) return false;

        // Hand the entry back to the seeder: it re-applies the Microsoft value on the next
        // run. Types that were never in the Microsoft list are removed (taggable by default).
        var inSeed = TagSupportSeeder.LoadSeed().FirstOrDefault(s => s.Type == type);
        if (inSeed.Type is null)
        {
            dbContext.ResourceTypeTagSupport.Remove(row);
        }
        else
        {
            row.SupportsTags = inSeed.SupportsTags;
            row.Source       = ResourceTypeTagSupport.SourceMicrosoft;
            row.Notes        = null;
            row.UpdatedAt    = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    /// <inheritdoc />
    public async Task<TagComplianceSummary> GetComplianceAsync(
        IReadOnlyList<Guid> tenancyIds, IReadOnlyList<string> requiredKeys, CancellationToken ct = default)
    {
        var keys = requiredKeys.Where(k => !string.IsNullOrWhiteSpace(k)).Select(k => k.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var tenancies = await dbContext.AzureTenancies
            .AsNoTracking()
            .Where(t => tenancyIds.Contains(t.Id))
            .SelectMany(t => t.Subscriptions.Select(s => new { s.SubscriptionId, TenancyId = t.Id, TenancyName = t.Name }))
            .ToListAsync(ct);

        var subToTenancy = tenancies.ToDictionary(x => x.SubscriptionId, x => (x.TenancyId, x.TenancyName),
            StringComparer.OrdinalIgnoreCase);
        var subIds = subToTenancy.Keys.ToList();
        var nonTaggable = await GetNonTaggableTypesAsync(ct);

        var resources = dbContext.AllResources.Where(r => subIds.Contains(r.SubscriptionId));

        // Resource count per subscription and type: small result, lets us split taggable from
        // non-taggable without pulling every row.
        var typeCounts = await resources
            .GroupBy(r => new { r.SubscriptionId, r.ArmResourceType })
            .Select(g => new { g.Key.SubscriptionId, g.Key.ArmResourceType, Count = g.Count() })
            .ToListAsync(ct);

        // (resource, key) pairs that are satisfied, for the required keys only.
        var satisfied = keys.Count == 0
            ? []
            : await dbContext.ResourceTags
                .Where(t => keys.Contains(t.Key) && t.Value.Trim() != "")
                .Join(resources, t => t.ArmResourceId, r => r.ArmResourceId,
                    (t, r) => new { r.SubscriptionId, r.ArmResourceType, r.ArmResourceId, t.Key })
                .Distinct()
                .ToListAsync(ct);

        var keyLookup = keys.ToDictionary(k => k, k => k, StringComparer.OrdinalIgnoreCase);

        TagComplianceCounts Build(Func<string, bool> inScope)
        {
            var taggable = 0;
            var excluded = 0;
            foreach (var c in typeCounts.Where(c => inScope(c.SubscriptionId)))
            {
                if (nonTaggable.Contains(c.ArmResourceType)) excluded += c.Count;
                else taggable += c.Count;
            }

            var perKey = keys.ToDictionary(k => k, _ => 0);
            var keysPerResource = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in satisfied)
            {
                if (!inScope(row.SubscriptionId) || nonTaggable.Contains(row.ArmResourceType)) continue;
                perKey[keyLookup[row.Key]]++;
                keysPerResource[row.ArmResourceId] = keysPerResource.GetValueOrDefault(row.ArmResourceId) + 1;
            }

            var full = keys.Count == 0 ? taggable : keysPerResource.Count(kv => kv.Value >= keys.Count);
            return new TagComplianceCounts(taggable, full, perKey, excluded);
        }

        var perTenancy = subToTenancy.Values
            .GroupBy(v => v.TenancyId)
            .Select(g =>
            {
                var tenancySubs = subToTenancy.Where(kv => kv.Value.TenancyId == g.Key)
                    .Select(kv => kv.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
                return new TenancyTagCompliance(g.Key, g.First().TenancyName, Build(tenancySubs.Contains));
            })
            .OrderBy(t => t.TenancyName)
            .ToList();

        return new TagComplianceSummary(keys, Build(_ => true), perTenancy);
    }
}
