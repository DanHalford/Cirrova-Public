using Cirrova.Core.Interfaces;

namespace Cirrova.Core.Models.Resources;

/// <summary>
/// Represents an <c>microsoft.cognitiveservices/accounts</c> resource enriched with
/// ARM metadata and Azure Monitor usage metrics.
/// The <see cref="Kind"/> property identifies the specific AI service
/// (e.g. <c>OpenAI</c>, <c>TextAnalytics</c>, <c>ComputerVision</c>, <c>SpeechServices</c>).
/// </summary>
public class CognitiveServicesResource : AzureResourceBase, IHasMetrics
{
    // ── ARM metadata ─────────────────────────────────────────────────────────

    /// <summary>
    /// The Cognitive Services kind — identifies the specific AI service deployed
    /// (e.g. OpenAI, TextAnalytics, ComputerVision, SpeechServices, FormRecognizer).
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>SKU name (e.g. S0, S1, F0, Commitment).</summary>
    public string? SkuName { get; init; }

    /// <summary>The service endpoint URL.</summary>
    public string? Endpoint { get; init; }

    /// <summary>Whether public network access is enabled (<c>Enabled</c> | <c>Disabled</c>).</summary>
    public string? PublicNetworkAccess { get; init; }

    /// <summary>Custom subdomain name if configured; null otherwise.</summary>
    public string? CustomSubDomainName { get; init; }

    // ── Usage metrics — aggregated over the collection window ─────────────

    /// <summary>Total API calls made during the collection window.</summary>
    public double? TotalCallsTotal { get; init; }

    /// <summary>Successful API calls during the collection window.</summary>
    public double? SuccessfulCallsTotal { get; init; }

    /// <summary>Total errors (server + client) during the collection window.</summary>
    public double? TotalErrorsTotal { get; init; }

    /// <summary>Calls blocked due to quota throttling during the collection window.</summary>
    public double? BlockedCallsTotal { get; init; }

    /// <summary>
    /// Total token-based calls during the collection window.
    /// Only populated for <c>OpenAI</c> kind accounts; null for all others.
    /// </summary>
    public double? TotalTokenCallsTotal { get; init; }

    /// <summary>Average API response latency in milliseconds.</summary>
    public double? LatencyAvg { get; init; }

    /// <summary>95th-percentile API response latency in milliseconds.</summary>
    public double? LatencyP95 { get; init; }

    // ── Time-series data ──────────────────────────────────────────────────

    public DateTime? MetricsCollectedAt { get; init; }

    /// <summary>
    /// Hourly metric data points populated during enrichment.
    /// Transient — extracted by the collection pipeline and written to ResourceMetricDataPoints;
    /// never persisted on this entity.
    /// </summary>
    public IReadOnlyList<ResourceMetricDataPoint> MetricDataPoints { get; init; } = [];

    /// <inheritdoc />
    public IReadOnlyList<ResourceMetricDataPoint> GetMetricDataPoints() => MetricDataPoints;
}
