using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IAzureLocationRepository"/>.
/// Stores ARM location name → display name mappings fetched from the Azure Locations API.
/// </summary>
public class AzureLocationRepository(CirrovaDbContext dbContext) : IAzureLocationRepository
{
    /// <inheritdoc />
    public async Task<Dictionary<string, string>> GetDisplayNameLookupAsync(CancellationToken cancellationToken = default)
    {
        return await dbContext.AzureLocations
            .ToDictionaryAsync(l => l.Name, l => l.DisplayName, StringComparer.OrdinalIgnoreCase, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<DateTime?> GetLastRefreshedAtAsync(CancellationToken cancellationToken = default)
    {
        if (!await dbContext.AzureLocations.AnyAsync(cancellationToken))
            return null;

        return await dbContext.AzureLocations.MaxAsync(l => l.LastRefreshedAt, cancellationToken);
    }

    /// <inheritdoc />
    public async Task UpsertAsync(
        IEnumerable<(string Name, string DisplayName, string? RegionalDisplayName)> locations,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;

        var existing = await dbContext.AzureLocations
            .ToDictionaryAsync(l => l.Name, StringComparer.OrdinalIgnoreCase, cancellationToken);

        foreach (var (name, displayName, regionalDisplayName) in locations)
        {
            if (existing.TryGetValue(name, out var loc))
            {
                loc.DisplayName = displayName;
                loc.RegionalDisplayName = regionalDisplayName;
                loc.LastRefreshedAt = now;
            }
            else
            {
                dbContext.AzureLocations.Add(new AzureLocation
                {
                    Name = name,
                    DisplayName = displayName,
                    RegionalDisplayName = regionalDisplayName,
                    LastRefreshedAt = now
                });
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
