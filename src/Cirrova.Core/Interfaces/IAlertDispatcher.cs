using Cirrova.Core.Models.Alerting;

namespace Cirrova.Core.Interfaces;

/// <summary>
/// Central alert router. Receives platform events, evaluates all enabled org-level
/// alert rules, and dispatches notifications to the configured channels.
/// </summary>
public interface IAlertDispatcher
{
    Task DispatchAsync(AlertEvent alertEvent, CancellationToken ct = default);

    /// <summary>
    /// Sends a test notification directly to a single channel, bypassing rule evaluation
    /// and deduplication. Used by the channel test endpoint.
    /// </summary>
    Task<(bool Success, string? Error)> SendTestToChannelAsync(AlertChannel channel, CancellationToken ct = default);

    /// <summary>
    /// Sends a sample notification for a rule's event type to every channel attached to that
    /// rule, bypassing scope matching and deduplication. Lets an admin confirm the rule fans
    /// out to all its channels and that each renders the right template. Nothing is written to
    /// delivery history, so the real event's dedup key is unaffected.
    /// </summary>
    Task<IReadOnlyList<AlertRuleTestResult>> SendTestForRuleAsync(AlertRule rule, CancellationToken ct = default);
}
