using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Alerting;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class AlertRuleRepository(CirrovaDbContext db) : IAlertRuleRepository
{
    public async Task<IReadOnlyList<AlertRule>> GetByOrganisationAsync(
        Guid organisationId, AlertEventType? eventType = null, CancellationToken ct = default)
    {
        var query = db.AlertRules.Where(r => r.OrganisationId == organisationId);
        if (eventType.HasValue)
            query = query.Where(r => r.EventType == eventType.Value);
        return await query.OrderBy(r => r.Name).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AlertRule>> GetEnabledByOrganisationAndEventAsync(
        Guid organisationId, AlertEventType eventType, CancellationToken ct = default)
    {
        return await db.AlertRules
            .Where(r => r.OrganisationId == organisationId
                     && r.EventType == eventType
                     && r.IsEnabled)
            .ToListAsync(ct);
    }

    public async Task<AlertRule?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.AlertRules.FindAsync([id], ct);

    public async Task<AlertRule> CreateAsync(AlertRule rule, CancellationToken ct = default)
    {
        rule.CreatedAt = DateTime.UtcNow;
        db.AlertRules.Add(rule);
        await db.SaveChangesAsync(ct);
        return rule;
    }

    public async Task<bool> UpdateAsync(AlertRule rule, CancellationToken ct = default)
    {
        var existing = await db.AlertRules.FindAsync([rule.Id], ct);
        if (existing is null) return false;

        existing.Name = rule.Name;
        existing.EventType = rule.EventType;
        existing.IsEnabled = rule.IsEnabled;
        existing.ScopeJson = rule.ScopeJson;
        existing.ChannelIdsJson = rule.ChannelIdsJson;
        existing.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var existing = await db.AlertRules.FindAsync([id], ct);
        if (existing is null) return false;

        db.AlertRules.Remove(existing);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<AlertRuleDelivery>> GetDeliveriesAsync(
        Guid ruleId, int skip, int take, CancellationToken ct = default)
    {
        return await db.AlertRuleDeliveries
            .Where(d => d.AlertRuleId == ruleId)
            .OrderByDescending(d => d.AttemptedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(ct);
    }

    public async Task<bool> DeliveryExistsAsync(
        Guid channelId, string entityId, string entityStateKey, CancellationToken ct = default)
    {
        // Deliberately not scoped to a rule: dedup is per channel per event instance, so a
        // channel shared by several matching rules receives exactly one delivery.
        return await db.AlertRuleDeliveries.AnyAsync(d =>
            d.AlertChannelId == channelId &&
            d.EntityId == entityId &&
            d.EntityStateKey == entityStateKey &&
            d.Status == AlertDeliveryStatus.Delivered, ct);
    }

    public async Task RecordDeliveryAsync(AlertRuleDelivery delivery, CancellationToken ct = default)
    {
        delivery.AttemptedAt = DateTime.UtcNow;
        db.AlertRuleDeliveries.Add(delivery);
        await db.SaveChangesAsync(ct);
    }
}
