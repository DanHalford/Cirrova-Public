using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class TenancyWebhookDelivery
{
    public Guid Id { get; set; }
    public Guid WebhookId { get; set; }
    public Guid TenancyId { get; set; }
    public string EventType { get; set; } = string.Empty;

    /// <summary>The serialised JSON payload that was (or will be) sent.</summary>
    public string Payload { get; set; } = string.Empty;

    /// <summary>Running count of delivery attempts made so far (0 = not yet attempted).</summary>
    public int AttemptNumber { get; set; }

    public DateTime AttemptedAt { get; set; }

    /// <summary>When the next retry should be made. Null once delivered or permanently failed.</summary>
    public DateTime? NextRetryAt { get; set; }

    public WebhookDeliveryStatus Status { get; set; }
    public int? ResponseStatusCode { get; set; }

    /// <summary>First 1 000 characters of the response body (for diagnostics).</summary>
    public string? ResponseBody { get; set; }

    public string? ErrorMessage { get; set; }

    public TenancyWebhook Webhook { get; set; } = null!;
}
