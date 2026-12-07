using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);
    Task<User?> GetByExternalIdentityAsync(string issuer, string subject, CancellationToken cancellationToken = default);
    Task<User> CreateAsync(User user, CancellationToken cancellationToken = default);
    Task UpdateLastLoginAsync(Guid userId, CancellationToken cancellationToken = default);
    Task UpdateDisplayNameAsync(Guid userId, string displayName, CancellationToken cancellationToken = default);
    Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default);
    /// <summary>
    /// Links an SSO identity to an account that has none yet. Returns false, changing nothing,
    /// if the account is already linked.
    /// </summary>
    Task<bool> LinkExternalIdentityAsync(Guid userId, string issuer, string subject, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ApiKey>> GetApiKeysAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ApiKey?> GetApiKeyByHashAsync(string keyHash, CancellationToken cancellationToken = default);
    Task<ApiKey> CreateApiKeyAsync(ApiKey key, CancellationToken cancellationToken = default);
    Task<ApiKey?> RevokeApiKeyAsync(Guid keyId, Guid userId, CancellationToken cancellationToken = default);
    Task UpdateApiKeyLastUsedAsync(Guid keyId, CancellationToken cancellationToken = default);
    Task SetMustChangePasswordAsync(Guid userId, bool mustChange, CancellationToken cancellationToken = default);
    Task SetIsDisabledAsync(Guid userId, bool isDisabled, CancellationToken cancellationToken = default);
    Task SetTotpAsync(Guid userId, string? encryptedSecret, bool enabled, CancellationToken cancellationToken = default);
    Task SetPasswordResetTokenAsync(Guid userId, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);
    Task<User?> GetByPasswordResetTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task ClearPasswordResetTokenAsync(Guid userId, CancellationToken cancellationToken = default);
    Task SetInvitationTokenAsync(Guid userId, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default);
    Task<User?> GetByInvitationTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default);
    Task ClearInvitationTokenAsync(Guid userId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Sets the user's home time zone. Pass null to fall back to UTC.</summary>
    Task UpdateTimeZoneAsync(Guid userId, string? timeZoneId, CancellationToken cancellationToken = default);

    /// <summary>Subscribes or unsubscribes the user from the weekly insight and anomaly digest.</summary>
    Task SetWeeklyDigestEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns every enabled user who is subscribed to the weekly digest. Used by the
    /// digest background pass; the per-organisation and per-tenancy scoping of the content
    /// is applied separately for each recipient.
    /// </summary>
    Task<IReadOnlyList<User>> GetWeeklyDigestSubscribersAsync(CancellationToken cancellationToken = default);

    /// <summary>Records that the weekly digest was sent to the user at the given UTC time.</summary>
    Task MarkWeeklyDigestSentAsync(Guid userId, DateTime sentAtUtc, CancellationToken cancellationToken = default);

    // ── Passkeys ──────────────────────────────────────────────────────────────
    // Every method that takes a passkey ID also takes the owning user ID and matches on both,
    // so a caller can only ever see or change their own credentials.

    Task<IReadOnlyList<UserPasskey>> GetPasskeysAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasPasskeysAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves a credential presented at sign-in. Unscoped by design — the caller is anonymous
    /// at that point — so the result must be checked against the assertion's user handle.
    /// </summary>
    Task<UserPasskey?> GetPasskeyByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken = default);

    Task<bool> PasskeyCredentialExistsAsync(byte[] credentialId, CancellationToken cancellationToken = default);
    Task<UserPasskey> CreatePasskeyAsync(UserPasskey passkey, CancellationToken cancellationToken = default);
    Task RecordPasskeyUseAsync(Guid passkeyId, long signCount, bool isBackedUp, CancellationToken cancellationToken = default);
    Task<UserPasskey?> RenamePasskeyAsync(Guid passkeyId, Guid userId, string name, CancellationToken cancellationToken = default);
    Task<UserPasskey?> DeletePasskeyAsync(Guid passkeyId, Guid userId, CancellationToken cancellationToken = default);
}
