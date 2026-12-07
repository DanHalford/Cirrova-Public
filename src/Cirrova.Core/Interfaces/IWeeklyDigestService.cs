namespace Cirrova.Core.Interfaces;

/// <summary>
/// Builds and sends the weekly summary of open insights and cost anomalies.
/// Each email is scoped to a single organisation membership and to the tenancies
/// the recipient may access within that organisation.
/// </summary>
public interface IWeeklyDigestService
{
    /// <summary>
    /// Sends the digest to every subscriber whose local Monday 00:00 boundary has passed
    /// since their last digest. Returns the number of emails sent.
    /// </summary>
    Task<int> RunPassAsync(DateTime nowUtc, CancellationToken ct = default);

    /// <summary>
    /// Sends the digest to a single user immediately, ignoring the weekly schedule and
    /// without recording it as the scheduled send. Used for the "send me a preview" action.
    /// Returns the number of emails sent (one per organisation the user belongs to).
    /// </summary>
    Task<int> SendPreviewAsync(Guid userId, CancellationToken ct = default);
}
