namespace Cirrova.Core.Interfaces;

public interface ICostAnomalyDetector
{
    /// <summary>
    /// Analyses recent daily cost data for the given subscriptions, detects anomalies
    /// by comparing against a rolling baseline, and persists the results.
    /// </summary>
    Task DetectAsync(IEnumerable<string> subscriptionIds, CancellationToken ct = default);
}
