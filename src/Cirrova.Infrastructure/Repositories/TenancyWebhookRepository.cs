using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class TenancyWebhookRepository(CirrovaDbContext db) : ITenancyWebhookRepository
{
    public Task<List<TenancyWebhook>> GetByTenancyIdAsync(Guid tenancyId, CancellationToken ct = default) =>
        db.TenancyWebhooks
          .AsNoTracking()
          .Where(w => w.TenancyId == tenancyId)
          .OrderBy(w => w.Name)
          .ToListAsync(ct);

    public Task<TenancyWebhook?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        db.TenancyWebhooks.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct);

    public async Task<List<TenancyWebhook>> GetEnabledForEventAsync(
        Guid tenancyId, WebhookEventType eventType, CancellationToken ct = default)
    {
        // Load all enabled webhooks for the tenancy; filter event type in memory
        // because EventTypesJson is not a mapped column that EF can query.
        var candidates = await db.TenancyWebhooks
            .AsNoTracking()
            .Where(w => w.TenancyId == tenancyId && w.IsEnabled)
            .ToListAsync(ct);

        return candidates
            .Where(w => w.EventTypes.Contains(eventType))
            .ToList();
    }

    public async Task<TenancyWebhook> CreateAsync(TenancyWebhook webhook, CancellationToken ct = default)
    {
        db.TenancyWebhooks.Add(webhook);
        await db.SaveChangesAsync(ct);
        return webhook;
    }

    public async Task UpdateAsync(TenancyWebhook webhook, CancellationToken ct = default)
    {
        db.TenancyWebhooks.Update(webhook);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var webhook = await db.TenancyWebhooks.FindAsync([id], ct);
        if (webhook is not null)
        {
            db.TenancyWebhooks.Remove(webhook);
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<TenancyWebhookDelivery> CreateDeliveryAsync(
        TenancyWebhookDelivery delivery, CancellationToken ct = default)
    {
        db.TenancyWebhookDeliveries.Add(delivery);
        await db.SaveChangesAsync(ct);
        return delivery;
    }

    public async Task UpdateDeliveryAsync(TenancyWebhookDelivery delivery, CancellationToken ct = default)
    {
        db.TenancyWebhookDeliveries.Update(delivery);
        await db.SaveChangesAsync(ct);
    }

    public Task<List<TenancyWebhookDelivery>> GetPendingRetriesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return db.TenancyWebhookDeliveries
            .Where(d => d.Status == WebhookDeliveryStatus.Retrying && d.NextRetryAt <= now)
            .OrderBy(d => d.NextRetryAt)
            .Take(100)
            .ToListAsync(ct);
    }
}
