using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class PlatformSettingsRepository(CirrovaDbContext dbContext) : IPlatformSettingsRepository
{
    private const int SingletonId = 1;

    public async Task<PlatformSettings> GetAsync(CancellationToken ct = default) =>
        await dbContext.PlatformSettings
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == SingletonId, ct)
        ?? new PlatformSettings { Id = SingletonId };

    public async Task UpsertAsync(PlatformSettings settings, CancellationToken ct = default)
    {
        settings.Id = SingletonId;

        var existing = await dbContext.PlatformSettings
            .FirstOrDefaultAsync(p => p.Id == SingletonId, ct);

        if (existing is null)
        {
            dbContext.PlatformSettings.Add(settings);
        }
        else
        {
            existing.EmailSenderAddress     = settings.EmailSenderAddress;
            existing.EmailSenderDisplayName = settings.EmailSenderDisplayName;
        }

        await dbContext.SaveChangesAsync(ct);
    }
}
