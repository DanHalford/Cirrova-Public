using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IWebhookService
{
    /// <summary>
    /// Looks up all enabled webhooks for <paramref name="tenancyId"/> that subscribe to
    /// <paramref name="eventType"/>, creates a delivery record for each, and attempts delivery.
    /// Failed deliveries are scheduled for retry automatically.
    /// </summary>
    Task DispatchAsync(
        Guid tenancyId,
        WebhookEventType eventType,
        object payload,
        Guid? organisationId,
        CancellationToken ct = default);

    /// <summary>Sends a test payload to the webhook immediately, without creating a delivery record.</summary>
    Task<bool> SendTestAsync(TenancyWebhook webhook, string tenancyName, CancellationToken ct = default);

    /// <summary>Retries all delivery records that are due for their next attempt.</summary>
    Task RetryPendingDeliveriesAsync(CancellationToken ct = default);
}
