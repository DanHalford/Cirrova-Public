namespace Cirrova.Core.Interfaces;

public interface IBudgetAlertService
{
    /// <summary>
    /// Checks all budgets for the given subscriptions against their configured alert thresholds
    /// and sends notification emails for any thresholds newly crossed this period.
    /// </summary>
    Task CheckAndSendAlertsAsync(IReadOnlyList<string> subscriptionIds, CancellationToken ct = default);
}
