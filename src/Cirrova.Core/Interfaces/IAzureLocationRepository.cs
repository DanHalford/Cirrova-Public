namespace Cirrova.Core.Interfaces;

public interface IAzureLocationRepository
{
    /// <summary>Returns a case-insensitive map of ARM location name → display name.</summary>
    Task<Dictionary<string, string>> GetDisplayNameLookupAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns the most recent <c>LastRefreshedAt</c> value, or null if no records exist.</summary>
    Task<DateTime?> GetLastRefreshedAtAsync(CancellationToken cancellationToken = default);

    /// <summary>Inserts or updates location records and stamps them with the current UTC time.</summary>
    Task UpsertAsync(
        IEnumerable<(string Name, string DisplayName, string? RegionalDisplayName)> locations,
        CancellationToken cancellationToken = default);
}
