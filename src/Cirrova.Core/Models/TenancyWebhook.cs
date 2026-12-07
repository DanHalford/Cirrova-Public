using System.Text.Json;
using System.Text.Json.Serialization;
using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class TenancyWebhook
{
    public Guid Id { get; set; }
    public Guid TenancyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;

    /// <summary>JSON array of <see cref="WebhookEventType"/> string values this endpoint subscribes to.</summary>
    public string? EventTypesJson { get; set; }

    /// <summary>HMAC-SHA256 signing key used to sign outbound payloads.</summary>
    public string SigningKey { get; set; } = string.Empty;

    /// <summary>JSON object of custom HTTP headers to include with every delivery.</summary>
    public string? CustomHeadersJson { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public AzureTenancy Tenancy { get; set; } = null!;
    public ICollection<TenancyWebhookDelivery> Deliveries { get; set; } = [];

    [JsonIgnore]
    public IReadOnlyList<WebhookEventType> EventTypes =>
        string.IsNullOrWhiteSpace(EventTypesJson)
            ? []
            : JsonSerializer.Deserialize<List<WebhookEventType>>(EventTypesJson) ?? [];

    [JsonIgnore]
    public IReadOnlyDictionary<string, string> CustomHeaders =>
        string.IsNullOrWhiteSpace(CustomHeadersJson)
            ? new Dictionary<string, string>()
            : JsonSerializer.Deserialize<Dictionary<string, string>>(CustomHeadersJson)
              ?? new Dictionary<string, string>();
}
