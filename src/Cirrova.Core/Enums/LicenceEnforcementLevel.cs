namespace Cirrova.Core.Enums;

public enum LicenceEnforcementLevel
{
    /// <summary>Full access — licence is active and not expired.</summary>
    Active = 0,

    /// <summary>
    /// Trial expired, within the 7-day read-only grace period.
    /// Data syncs, new reports, new events, and insights/anomalies access are blocked.
    /// </summary>
    TrialGrace = 1,

    /// <summary>
    /// Paid licence expired, within the 30-day read-only grace period.
    /// Data syncs and insights/anomalies access are blocked; report and event creation remain available.
    /// </summary>
    PaidGrace = 2,

    /// <summary>Grace period has ended — all access is blocked.</summary>
    Locked = 3,
}
