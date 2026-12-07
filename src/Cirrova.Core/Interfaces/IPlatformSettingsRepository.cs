using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface IPlatformSettingsRepository
{
    /// <summary>
    /// Returns the platform settings row, or a default (empty) instance if no row has been saved yet.
    /// </summary>
    Task<PlatformSettings> GetAsync(CancellationToken ct = default);

    /// <summary>
    /// Inserts or updates the singleton platform settings row.
    /// </summary>
    Task UpsertAsync(PlatformSettings settings, CancellationToken ct = default);
}
