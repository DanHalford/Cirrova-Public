using System.Text.Json.Serialization;

namespace Cirrova.Infrastructure.Logging;

/// <summary>
/// Maps a Serilog <see cref="Serilog.Events.LogEvent"/> to the ADX ApplicationLogs table schema.
/// </summary>
internal sealed class AdxLogEntry
{
    [JsonPropertyName("Timestamp")]
    public DateTime Timestamp { get; set; }

    [JsonPropertyName("Level")]
    public string Level { get; set; } = "";

    [JsonPropertyName("MessageTemplate")]
    public string MessageTemplate { get; set; } = "";

    [JsonPropertyName("RenderedMessage")]
    public string RenderedMessage { get; set; } = "";

    [JsonPropertyName("Exception")]
    public string? Exception { get; set; }

    [JsonPropertyName("OrganisationId")]
    public string? OrganisationId { get; set; }

    [JsonPropertyName("UserId")]
    public string? UserId { get; set; }

    [JsonPropertyName("EventType")]
    public string? EventType { get; set; }

    [JsonPropertyName("IpAddress")]
    public string? IpAddress { get; set; }

    [JsonPropertyName("UserAgent")]
    public string? UserAgent { get; set; }

    /// <summary>Remaining Serilog properties serialised as a JSON object string for the dynamic ADX column.</summary>
    [JsonPropertyName("Properties")]
    public string? Properties { get; set; }
}
