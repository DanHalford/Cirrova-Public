namespace Cirrova.Core.Models.Identity;

public class User
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }

    /// <summary>Issuer (<c>iss</c>) of the OpenID Connect provider this account is linked to, set on first SSO sign-in.</summary>
    public string? ExternalIssuer { get; set; }

    /// <summary>Subject (<c>sub</c>) of the linked provider identity; unique together with <see cref="ExternalIssuer"/>.</summary>
    public string? ExternalSubject { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }

    /// <summary>When true, the user must change their password before proceeding (set for new invited local accounts).</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>When true, the account is suspended and the user cannot log in by any means.</summary>
    public bool IsDisabled { get; set; }

    /// <summary>DataProtection-encrypted TOTP secret key. Null when TOTP is not configured.</summary>
    public string? TotpSecretEncrypted { get; set; }

    /// <summary>Whether TOTP MFA is active for this account.</summary>
    public bool TotpEnabled { get; set; }

    /// <summary>SHA-256 hash of the self-service password reset token. Null when no reset is pending.</summary>
    public string? PasswordResetTokenHash { get; set; }

    /// <summary>When the pending password reset token expires.</summary>
    public DateTime? PasswordResetTokenExpiresAt { get; set; }

    /// <summary>SHA-256 hash of the pending invitation token. Null once the invitation is accepted or not applicable.</summary>
    public string? InvitationTokenHash { get; set; }

    /// <summary>When the pending invitation token expires.</summary>
    public DateTime? InvitationTokenExpiresAt { get; set; }

    /// <summary>
    /// The user's home time zone, as an IANA identifier (e.g. <c>Europe/London</c>).
    /// Null means UTC. Used to decide when scheduled communications such as the weekly
    /// digest should land in the user's local morning.
    /// </summary>
    public string? TimeZoneId { get; set; }

    /// <summary>
    /// Whether the user receives the weekly summary of open insights and anomalies.
    /// New users are subscribed by default; they can unsubscribe from their profile.
    /// </summary>
    public bool WeeklyDigestEnabled { get; set; } = true;

    /// <summary>
    /// UTC timestamp of the last weekly digest sent to this user. Null if one has never
    /// been sent. Used to guarantee at most one digest per weekly boundary, even across
    /// restarts and missed passes.
    /// </summary>
    public DateTime? WeeklyDigestLastSentAt { get; set; }

    public ICollection<OrganisationMembership> OrganisationMemberships { get; set; } = [];
    public ICollection<TenancyMembership> TenancyMemberships { get; set; } = [];
    public ICollection<ApiKey> ApiKeys { get; set; } = [];
    public ICollection<UserPasskey> Passkeys { get; set; } = [];
    public ICollection<UserFavourite> Favourites { get; set; } = [];
}
