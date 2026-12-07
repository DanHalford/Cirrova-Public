namespace Cirrova.Core.Interfaces;

public interface ITotpService
{
    /// <summary>Generates a new random TOTP secret key (Base32-encoded).</summary>
    string GenerateSecret();

    /// <summary>Returns the <c>otpauth://totp/...</c> URI for registration in an authenticator app.</summary>
    string GetProvisioningUri(string secret, string accountName, string issuer = "Cirrova");

    /// <summary>Verifies a 6-digit TOTP code against the provided secret. Allows a ±1 time-step window.</summary>
    bool Verify(string secret, string code);

    /// <summary>Encrypts a TOTP secret for storage at rest.</summary>
    string Encrypt(string secret);

    /// <summary>Decrypts a previously encrypted TOTP secret.</summary>
    string Decrypt(string encryptedSecret);
}
