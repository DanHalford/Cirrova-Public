namespace Cirrova.Core.Models.Identity;

public class Organisation
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;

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

    public ICollection<OrganisationMembership> Members { get; set; } = [];
    public ICollection<AzureTenancy> Tenancies { get; set; } = [];
}
