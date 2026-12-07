using Cirrova.Core.Enums;
using Cirrova.Core.Models.Alerting;

namespace Cirrova.Core.Interfaces;

public interface IAlertRuleRepository
{
    Task<IReadOnlyList<AlertRule>> GetByOrganisationAsync(Guid organisationId, AlertEventType? eventType = null, CancellationToken ct = default);
    Task<IReadOnlyList<AlertRule>> GetEnabledByOrganisationAndEventAsync(Guid organisationId, AlertEventType eventType, CancellationToken ct = default);
    Task<AlertRule?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AlertRule> CreateAsync(AlertRule rule, CancellationToken ct = default);
    Task<bool> UpdateAsync(AlertRule rule, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AlertRuleDelivery>> GetDeliveriesAsync(Guid ruleId, int skip, int take, CancellationToken ct = default);
    /// <summary>
    /// True if this channel has already had a delivery for this event instance, from any rule.
    /// A recipient wants one alert per channel per event, so overlapping rules that share a
    /// channel must not each produce a delivery to it.
    /// </summary>
    Task<bool> DeliveryExistsAsync(Guid channelId, string entityId, string entityStateKey, CancellationToken ct = default);
    Task RecordDeliveryAsync(AlertRuleDelivery delivery, CancellationToken ct = default);
}
