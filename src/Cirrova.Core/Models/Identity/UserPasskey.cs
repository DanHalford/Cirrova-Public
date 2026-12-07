namespace Cirrova.Core.Models.Identity;

/// <summary>
/// A WebAuthn credential (passkey) registered to a user. The WebAuthn user handle for every
/// passkey is the user's <see cref="User.Id"/> as bytes, so a credential is resolved to its
/// owner by <see cref="CredentialId"/> and the handle is checked against <see cref="UserId"/>.
/// </summary>
public class UserPasskey
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }

    /// <summary>Raw credential ID chosen by the authenticator (up to 1023 bytes).</summary>
    public byte[] CredentialId { get; init; } = [];

    /// <summary>COSE-encoded public key used to verify assertions.</summary>
    public byte[] PublicKey { get; init; } = [];

    /// <summary>Last signature counter seen. Synced passkeys always report 0.</summary>
    public long SignCount { get; set; }

    /// <summary>Authenticator model identifier, when the authenticator discloses one.</summary>
    public Guid AaGuid { get; init; }

    /// <summary>Comma-separated transport hints (e.g. <c>internal,hybrid</c>) reported at registration.</summary>
    public string? Transports { get; init; }

    public bool IsBackupEligible { get; init; }
    public bool IsBackedUp { get; set; }

    public string AttestationFormat { get; init; } = string.Empty;

    /// <summary>User-chosen label, e.g. "Work laptop".</summary>
    public string Name { get; set; } = string.Empty;

    public DateTime CreatedAt { get; init; }
    public DateTime? LastUsedAt { get; set; }

    public User User { get; init; } = null!;
}
