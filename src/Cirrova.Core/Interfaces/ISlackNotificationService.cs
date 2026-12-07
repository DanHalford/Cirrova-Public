using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ISlackNotificationService
{
    /// <summary>
    /// Posts a Block Kit anomaly alert to the given Slack incoming webhook URL.
    /// </summary>
    Task SendAnomalyAlertAsync(
        string webhookUrl,
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures,
        CancellationToken ct = default);

    /// <summary>
    /// Posts a test message to the given Slack incoming webhook URL.
    /// Returns true if the webhook accepted the request, false otherwise.
    /// </summary>
    Task<bool> SendTestAsync(string webhookUrl, string tenancyName, CancellationToken ct = default);
}
