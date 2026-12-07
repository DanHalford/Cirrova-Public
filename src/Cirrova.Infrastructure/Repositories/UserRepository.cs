using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class UserRepository(CirrovaDbContext dbContext) : IUserRepository
{
    public async Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == email.ToLowerInvariant(), cancellationToken);

    public async Task<User?> GetByExternalIdentityAsync(string issuer, string subject, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.ExternalIssuer == issuer && u.ExternalSubject == subject, cancellationToken);

    public async Task<User> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync(cancellationToken);
        return user;
    }

    public async Task UpdateLastLoginAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.LastLoginAt, DateTime.UtcNow),
                cancellationToken);

    public async Task UpdateDisplayNameAsync(Guid userId, string displayName, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.DisplayName, displayName),
                cancellationToken);

    public async Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.PasswordHash, passwordHash),
                cancellationToken);

    public async Task<bool> LinkExternalIdentityAsync(Guid userId, string issuer, string subject, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId && u.ExternalSubject == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.ExternalIssuer, issuer)
                      .SetProperty(u => u.ExternalSubject, subject),
                cancellationToken) == 1;

    public async Task<IReadOnlyList<ApiKey>> GetApiKeysAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.ApiKeys
            .AsNoTracking()
            .Where(k => k.UserId == userId && !k.IsRevoked)
            .OrderByDescending(k => k.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<ApiKey?> GetApiKeyByHashAsync(string keyHash, CancellationToken cancellationToken = default) =>
        await dbContext.ApiKeys
            .FirstOrDefaultAsync(k => k.KeyHash == keyHash, cancellationToken);

    public async Task<ApiKey> CreateApiKeyAsync(ApiKey key, CancellationToken cancellationToken = default)
    {
        dbContext.ApiKeys.Add(key);
        await dbContext.SaveChangesAsync(cancellationToken);
        return key;
    }

    public async Task<ApiKey?> RevokeApiKeyAsync(Guid keyId, Guid userId, CancellationToken cancellationToken = default)
    {
        var key = await dbContext.ApiKeys
            .FirstOrDefaultAsync(k => k.Id == keyId && k.UserId == userId, cancellationToken);
        if (key is null) return null;

        key.IsRevoked = true;
        key.RevokedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return key;
    }

    public async Task UpdateApiKeyLastUsedAsync(Guid keyId, CancellationToken cancellationToken = default) =>
        await dbContext.ApiKeys
            .Where(k => k.Id == keyId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(k => k.LastUsedAt, DateTime.UtcNow),
                cancellationToken);

    public async Task SetMustChangePasswordAsync(Guid userId, bool mustChange, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.MustChangePassword, mustChange),
                cancellationToken);

    public async Task SetIsDisabledAsync(Guid userId, bool isDisabled, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.IsDisabled, isDisabled),
                cancellationToken);

    public async Task SetTotpAsync(Guid userId, string? encryptedSecret, bool enabled, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.TotpSecretEncrypted, encryptedSecret)
                    .SetProperty(u => u.TotpEnabled, enabled),
                cancellationToken);

    public async Task SetPasswordResetTokenAsync(Guid userId, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.PasswordResetTokenHash, tokenHash)
                    .SetProperty(u => u.PasswordResetTokenExpiresAt, expiresAt),
                cancellationToken);

    public async Task<User?> GetByPasswordResetTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.PasswordResetTokenHash == tokenHash, cancellationToken);

    public async Task ClearPasswordResetTokenAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.PasswordResetTokenHash, (string?)null)
                    .SetProperty(u => u.PasswordResetTokenExpiresAt, (DateTime?)null),
                cancellationToken);

    public async Task SetInvitationTokenAsync(Guid userId, string tokenHash, DateTime expiresAt, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.InvitationTokenHash, tokenHash)
                    .SetProperty(u => u.InvitationTokenExpiresAt, expiresAt),
                cancellationToken);

    public async Task<User?> GetByInvitationTokenHashAsync(string tokenHash, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.InvitationTokenHash == tokenHash, cancellationToken);

    public async Task ClearInvitationTokenAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(u => u.InvitationTokenHash, (string?)null)
                    .SetProperty(u => u.InvitationTokenExpiresAt, (DateTime?)null),
                cancellationToken);

    public async Task DeleteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteDeleteAsync(cancellationToken);

    public async Task UpdateTimeZoneAsync(Guid userId, string? timeZoneId, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.TimeZoneId, timeZoneId),
                cancellationToken);

    public async Task SetWeeklyDigestEnabledAsync(Guid userId, bool enabled, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.WeeklyDigestEnabled, enabled),
                cancellationToken);

    public async Task<IReadOnlyList<User>> GetWeeklyDigestSubscribersAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .Where(u => u.WeeklyDigestEnabled && !u.IsDisabled)
            .OrderBy(u => u.Id)
            .ToListAsync(cancellationToken);

    public async Task MarkWeeklyDigestSentAsync(Guid userId, DateTime sentAtUtc, CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(u => u.WeeklyDigestLastSentAt, sentAtUtc),
                cancellationToken);

    public async Task<IReadOnlyList<UserPasskey>> GetPasskeysAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.UserPasskeys
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<bool> HasPasskeysAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await dbContext.UserPasskeys
            .AnyAsync(p => p.UserId == userId, cancellationToken);

    public async Task<UserPasskey?> GetPasskeyByCredentialIdAsync(byte[] credentialId, CancellationToken cancellationToken = default) =>
        await dbContext.UserPasskeys
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.CredentialId == credentialId, cancellationToken);

    public async Task<bool> PasskeyCredentialExistsAsync(byte[] credentialId, CancellationToken cancellationToken = default) =>
        await dbContext.UserPasskeys
            .AnyAsync(p => p.CredentialId == credentialId, cancellationToken);

    public async Task<UserPasskey> CreatePasskeyAsync(UserPasskey passkey, CancellationToken cancellationToken = default)
    {
        dbContext.UserPasskeys.Add(passkey);
        await dbContext.SaveChangesAsync(cancellationToken);
        return passkey;
    }

    public async Task RecordPasskeyUseAsync(Guid passkeyId, long signCount, bool isBackedUp, CancellationToken cancellationToken = default) =>
        await dbContext.UserPasskeys
            .Where(p => p.Id == passkeyId)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(p => p.SignCount, signCount)
                    .SetProperty(p => p.IsBackedUp, isBackedUp)
                    .SetProperty(p => p.LastUsedAt, DateTime.UtcNow),
                cancellationToken);

    public async Task<UserPasskey?> RenamePasskeyAsync(Guid passkeyId, Guid userId, string name, CancellationToken cancellationToken = default)
    {
        var passkey = await dbContext.UserPasskeys
            .FirstOrDefaultAsync(p => p.Id == passkeyId && p.UserId == userId, cancellationToken);
        if (passkey is null) return null;

        passkey.Name = name;
        await dbContext.SaveChangesAsync(cancellationToken);
        return passkey;
    }

    public async Task<UserPasskey?> DeletePasskeyAsync(Guid passkeyId, Guid userId, CancellationToken cancellationToken = default)
    {
        var passkey = await dbContext.UserPasskeys
            .FirstOrDefaultAsync(p => p.Id == passkeyId && p.UserId == userId, cancellationToken);
        if (passkey is null) return null;

        dbContext.UserPasskeys.Remove(passkey);
        await dbContext.SaveChangesAsync(cancellationToken);
        return passkey;
    }
}
