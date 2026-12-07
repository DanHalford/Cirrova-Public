using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ITeamsNotificationService
{
    /// <summary>
    /// Posts an Adaptive Card anomaly alert to the given Teams incoming webhook URL.
    /// </summary>
    Task SendAnomalyAlertAsync(
        string webhookUrl,
        CostAnomaly anomaly,
        string tenancyName,
        AnomalyAlertFigures figures,
        CancellationToken ct = default);

    /// <summary>
    /// Posts a test card to the given Teams incoming webhook URL.
    /// Returns true if the webhook accepted the request, false otherwise.
    /// </summary>
    Task<bool> SendTestAsync(string webhookUrl, string tenancyName, CancellationToken ct = default);
}
