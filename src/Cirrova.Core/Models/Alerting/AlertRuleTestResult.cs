using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Alerting;

/// <summary>
/// Outcome of a rule test send for a single channel attached to the rule.
/// Produced by <c>IAlertDispatcher.SendTestForRuleAsync</c>.
/// </summary>
public record AlertRuleTestResult(
    Guid ChannelId,
    string ChannelName,
    AlertChannelType? ChannelType,
    bool Success,
    string? Error);
