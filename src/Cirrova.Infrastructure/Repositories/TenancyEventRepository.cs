using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class TenancyEventRepository(CirrovaDbContext db) : ITenancyEventRepository
{
    public async Task<IReadOnlyList<TenancyEvent>> GetByTenancyAsync(
        Guid tenancyId,
        DateTime? from = null,
        DateTime? to = null,
        EventCategory? category = null,
        CancellationToken ct = default)
    {
        IQueryable<TenancyEvent> query = db.TenancyEvents
            .Where(e => e.TenancyId == tenancyId);

        if (from.HasValue)
            query = query.Where(e => e.OccurredAt >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.OccurredAt <= to.Value);

        if (category.HasValue)
            query = query.Where(e => e.Category == category.Value);

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<TenancyEvent>> GetForTenanciesAsync(
        IReadOnlyList<Guid> tenancyIds,
        DateTime? from = null,
        DateTime? to = null,
        EventCategory? category = null,
        CancellationToken ct = default)
    {
        if (tenancyIds.Count == 0) return [];

        IQueryable<TenancyEvent> query = db.TenancyEvents
            .Where(e => tenancyIds.Contains(e.TenancyId));

        if (from.HasValue)
            query = query.Where(e => e.OccurredAt >= from.Value);

        if (to.HasValue)
            query = query.Where(e => e.OccurredAt <= to.Value);

        if (category.HasValue)
            query = query.Where(e => e.Category == category.Value);

        return await query
            .OrderByDescending(e => e.OccurredAt)
            .ToListAsync(ct);
    }

    public async Task<TenancyEvent?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.TenancyEvents.FindAsync([id], ct);

    public async Task<TenancyEvent> CreateAsync(TenancyEvent tenancyEvent, CancellationToken ct = default)
    {
        tenancyEvent.CreatedAt = DateTime.UtcNow;
        db.TenancyEvents.Add(tenancyEvent);
        await db.SaveChangesAsync(ct);
        return tenancyEvent;
    }

    public async Task<bool> UpdateAsync(TenancyEvent tenancyEvent, CancellationToken ct = default)
    {
        var existing = await db.TenancyEvents.FindAsync([tenancyEvent.Id], ct);
        if (existing is null) return false;

        existing.Title = tenancyEvent.Title;
        existing.Description = tenancyEvent.Description;
        existing.Category = tenancyEvent.Category;
        existing.OccurredAt = tenancyEvent.OccurredAt;
        existing.TagKey = tenancyEvent.TagKey;
        existing.TagValue = tenancyEvent.TagValue;
        existing.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await db.TenancyEvents.FindAsync([id], ct);
        if (existing is null) return false;

        db.TenancyEvents.Remove(existing);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
