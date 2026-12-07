using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Identity;

public class Organisation
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// When true, collection runs are handled by the demo engine rather than the live Azure pipeline.
    /// All data (resources, costs, metrics) is synthetic. Credentials are never validated.
    /// </summary>
    public bool IsDemo { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// ISO 4217 currency code used as the default for cost display across the organisation.
    /// Defaults to USD when not configured.
    /// </summary>
    public string DefaultCurrency { get; set; } = "USD";

    /// <summary>When true, non-SSO members who have previously logged in must have TOTP MFA enabled.</summary>
    public bool EnforceMfa { get; set; }

    /// <summary>Raw bytes of the organisation's logo image, or null if none has been uploaded.</summary>
    public byte[]? LogoData { get; set; }

    /// <summary>MIME type of the logo (e.g. "image/png"), set alongside LogoData.</summary>
    public string? LogoMediaType { get; set; }

    /// <summary>
    /// Minutes from UTC midnight at which this organisation's first scheduled collection run fires
    /// within each <see cref="ScheduleIntervalHours"/> window.
    /// For example, offset 15 with interval 6 means runs fire at 00:15, 06:15, 12:15, 18:15 UTC.
    /// </summary>
    public int ScheduleOffsetMinutes { get; set; }

    /// <summary>
    /// How many hours between scheduled collection runs for this organisation. Defaults to 6.
    /// </summary>
    public int ScheduleIntervalHours { get; set; } = 6;

    // -----------------------------------------------------------------------
    // SaaS licensing — stores per-org licence terms for multi-tenant deployments.
    // SaasLicenceLevel is the source of truth for the plan tier. The nullable
    // override fields below take precedence over plan defaults when non-null,
    // allowing per-org customisation (e.g. Enterprise with a custom tenancy cap).
    // Use OrgLicenceEntitlements.For(org) to resolve effective limits.
    // -----------------------------------------------------------------------

    /// <summary>The named plan tier for this organisation.</summary>
    public SaasLicenceLevel SaasLicenceLevel { get; set; } = SaasLicenceLevel.None;

    /// <summary>True while the organisation is on a trial (regardless of licence level).</summary>
    public bool SaasIsTrial { get; set; }

    /// <summary>UTC timestamp when the trial began. Used to compute days elapsed for nudge emails.</summary>
    public DateTime? SaasTrialStartedAt { get; set; }

    /// <summary>
    /// Per-org override for maximum monitored resources. Null defers to the plan default.
    /// </summary>
    public int? SaasMaxResources { get; set; }

    /// <summary>
    /// Per-org override for maximum Azure tenancies. Null defers to the plan default.
    /// </summary>
    public int? SaasMaxTenancies { get; set; }

    /// <summary>Per-org override enabling multi-org. Null defers to the plan default.</summary>
    public bool SaasIsMultiOrg { get; set; }

    /// <summary>Per-org override enabling white-label. Null defers to the plan default.</summary>
    public bool SaasIsWhiteLabel { get; set; }

    /// <summary>
    /// When this organisation's subscription (or trial) expires.
    /// Null means no expiry has been set.
    /// </summary>
    public DateTime? SaasLicenceExpiresAt { get; set; }

    public ICollection<OrganisationMembership> Members { get; set; } = [];
    public ICollection<AzureTenancy> Tenancies { get; set; } = [];
}
