using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ITenancyWebhookRepository
{
    Task<List<TenancyWebhook>> GetByTenancyIdAsync(Guid tenancyId, CancellationToken ct = default);
    Task<TenancyWebhook?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<List<TenancyWebhook>> GetEnabledForEventAsync(Guid tenancyId, WebhookEventType eventType, CancellationToken ct = default);
    Task<TenancyWebhook> CreateAsync(TenancyWebhook webhook, CancellationToken ct = default);
    Task UpdateAsync(TenancyWebhook webhook, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task<TenancyWebhookDelivery> CreateDeliveryAsync(TenancyWebhookDelivery delivery, CancellationToken ct = default);
    Task UpdateDeliveryAsync(TenancyWebhookDelivery delivery, CancellationToken ct = default);
    Task<List<TenancyWebhookDelivery>> GetPendingRetriesAsync(CancellationToken ct = default);
}
