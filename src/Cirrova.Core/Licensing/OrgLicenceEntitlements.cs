using Cirrova.Core.Enums;
using Cirrova.Core.Models.Identity;
using System;

namespace Cirrova.Core.Licensing;

/// <summary>
/// Resolved entitlements for an organisation, derived from its plan tier with
/// any per-org overrides applied on top. Use <see cref="For"/> rather than
/// constructing directly.
/// </summary>
public sealed record OrgLicenceEntitlements
{
    /// <summary>Maximum Azure tenancies allowed. Null means unlimited.</summary>
    public int? MaxTenancies { get; init; }

    /// <summary>Maximum monitored resources allowed. Null means unlimited.</summary>
    public int? MaxResources { get; init; }

    /// <summary>Whether the org may create and use API keys.</summary>
    public bool ApiAccess { get; init; }

    /// <summary>Whether the org may configure Entra ID SSO.</summary>
    public bool SsoAccess { get; init; }

    /// <summary>Whether the org may create budgets and budget alerts.</summary>
    public bool BudgetsAndAlerts { get; init; }

    /// <summary>Whether the org may enable anomaly email alerts.</summary>
    public bool AnomalyEmailAlerts { get; init; }

    /// <summary>Whether the org may configure Teams webhook notifications (Control and above).</summary>
    public bool TeamsNotifications { get; init; }

    /// <summary>Whether the org may configure Slack webhook notifications (Control and above).</summary>
    public bool SlackNotifications { get; init; }

    /// <summary>Whether the org may create and manage org-level alert channels and rules (Control and above).</summary>
    public bool AlertRules { get; init; }

    /// <summary>
    /// Data retention window in days. Null means custom / no enforced limit
    /// (Enterprise and above).
    /// </summary>
    public int? RetentionDays { get; init; }

    /// <summary>Whether the multi-org (Partner) feature is active.</summary>
    public bool MultiOrg { get; init; }

    /// <summary>Whether white-labelling is active.</summary>
    public bool WhiteLabel { get; init; }

    /// <summary>
    /// Returns the current enforcement level for <paramref name="org"/> based on its
    /// licence expiry and grace-period rules. Call this to decide which operations to block.
    /// </summary>
    public static LicenceEnforcementLevel GetEnforcementLevel(Organisation org)
    {
        if (org.SaasLicenceLevel == SaasLicenceLevel.None)
            return LicenceEnforcementLevel.Locked;

        if (!org.SaasLicenceExpiresAt.HasValue)
            return LicenceEnforcementLevel.Active;

        var now = DateTime.UtcNow;

        if (org.SaasLicenceExpiresAt.Value > now)
            return LicenceEnforcementLevel.Active;

        var graceDays = org.SaasIsTrial ? 7 : 30;
        var graceEnd  = org.SaasLicenceExpiresAt.Value.AddDays(graceDays);

        if (now < graceEnd)
            return org.SaasIsTrial
                ? LicenceEnforcementLevel.TrialGrace
                : LicenceEnforcementLevel.PaidGrace;

        return LicenceEnforcementLevel.Locked;
    }

    /// <summary>
    /// Resolves the effective entitlements for <paramref name="org"/>.
    /// Plan defaults are applied first; non-null per-org override fields take precedence.
    /// </summary>
    public static OrgLicenceEntitlements For(Organisation org)
    {
        var defaults = PlanDefaults(org.SaasLicenceLevel);

        return defaults with
        {
            MaxTenancies   = org.SaasMaxTenancies ?? defaults.MaxTenancies,
            MaxResources   = org.SaasMaxResources ?? defaults.MaxResources,
            MultiOrg       = org.SaasIsMultiOrg   || defaults.MultiOrg,
            WhiteLabel     = org.SaasIsWhiteLabel  || defaults.WhiteLabel,
        };
    }

    private static OrgLicenceEntitlements PlanDefaults(SaasLicenceLevel level) => level switch
    {
        SaasLicenceLevel.Core => new()
        {
            MaxTenancies       = 1,
            MaxResources       = null,
            ApiAccess          = false,
            SsoAccess          = false,
            BudgetsAndAlerts   = false,
            AnomalyEmailAlerts = false,
            TeamsNotifications = false,
            SlackNotifications = false,
            AlertRules         = false,
            RetentionDays      = 90,
            MultiOrg           = false,
            WhiteLabel         = false,
        },

        // Trial grants Control-level access
        SaasLicenceLevel.Trial or SaasLicenceLevel.Control => new()
        {
            MaxTenancies       = 5,
            MaxResources       = null,
            ApiAccess          = true,
            SsoAccess          = true,
            BudgetsAndAlerts   = true,
            AnomalyEmailAlerts = true,
            TeamsNotifications = true,
            SlackNotifications = true,
            AlertRules         = true,
            RetentionDays      = 365,
            MultiOrg           = false,
            WhiteLabel         = false,
        },

        SaasLicenceLevel.Enterprise => new()
        {
            MaxTenancies       = null,
            MaxResources       = null,
            ApiAccess          = true,
            SsoAccess          = true,
            BudgetsAndAlerts   = true,
            AnomalyEmailAlerts = true,
            TeamsNotifications = true,
            SlackNotifications = true,
            AlertRules         = true,
            RetentionDays      = null,
            MultiOrg           = false,
            WhiteLabel         = false,
        },

        SaasLicenceLevel.Partner => new()
        {
            MaxTenancies       = null,
            MaxResources       = null,
            ApiAccess          = true,
            SsoAccess          = true,
            BudgetsAndAlerts   = true,
            AnomalyEmailAlerts = true,
            TeamsNotifications = true,
            SlackNotifications = true,
            AlertRules         = true,
            RetentionDays      = null,
            MultiOrg           = true,
            WhiteLabel         = true,
        },

        // None or any unrecognised level — no access
        _ => new()
        {
            MaxTenancies       = 0,
            MaxResources       = 0,
            ApiAccess          = false,
            SsoAccess          = false,
            BudgetsAndAlerts   = false,
            AnomalyEmailAlerts = false,
            TeamsNotifications = false,
            SlackNotifications = false,
            AlertRules         = false,
            RetentionDays      = 90,
            MultiOrg           = false,
            WhiteLabel         = false,
        },
    };
}
