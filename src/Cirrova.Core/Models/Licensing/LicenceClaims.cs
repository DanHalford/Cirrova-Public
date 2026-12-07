namespace Cirrova.Core.Models.Licensing;

public sealed class LicenceClaims
{
    public string LicenceId { get; init; } = string.Empty;
    public string LicensedTo { get; init; } = string.Empty;
    public DateTime IssuedAt { get; init; }

    /// <summary>
    /// Expiry date/time, or null for a perpetual licence (no <c>exp</c> claim in the token).
    /// </summary>
    public DateTime? ExpiresAt { get; init; }

    /// <summary>Maximum number of monitored resources. Null means unlimited.</summary>
    public int? MaxResources { get; init; }

    /// <summary>Maximum number of Azure tenancies / organisations. Null means unlimited.</summary>
    public int? MaxTenancies { get; init; }

    public bool IsMultiOrg { get; init; }
    public bool IsWhiteLabel { get; init; }
}
