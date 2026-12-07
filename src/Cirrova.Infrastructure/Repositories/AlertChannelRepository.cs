using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Alerting;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class AlertChannelRepository(CirrovaDbContext db) : IAlertChannelRepository
{
    public async Task<IReadOnlyList<AlertChannel>> GetByOrganisationAsync(
        Guid organisationId, CancellationToken ct = default)
    {
        return await db.AlertChannels
            .Where(c => c.OrganisationId == organisationId)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);
    }

    public async Task<AlertChannel?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.AlertChannels.FindAsync([id], ct);

    public async Task<AlertChannel> CreateAsync(AlertChannel channel, CancellationToken ct = default)
    {
        channel.CreatedAt = DateTime.UtcNow;
        db.AlertChannels.Add(channel);
        await db.SaveChangesAsync(ct);
        return channel;
    }

    public async Task<bool> UpdateAsync(AlertChannel channel, CancellationToken ct = default)
    {
        var existing = await db.AlertChannels.FindAsync([channel.Id], ct);
        if (existing is null) return false;

        existing.Name = channel.Name;
        existing.Type = channel.Type;
        existing.IsEnabled = channel.IsEnabled;
        existing.ConfigJson = channel.ConfigJson;
        existing.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await db.AlertChannels.FindAsync([id], ct);
        if (existing is null) return false;

        db.AlertChannels.Remove(existing);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
