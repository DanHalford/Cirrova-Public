using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using OtpNet;

namespace Cirrova.Infrastructure.Auth;

public class TotpService(IDataProtectionProvider dataProtectionProvider) : ITotpService
{
    private const string Purpose = "Cirrova.TotpSecret.v1";
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector(Purpose);

    public string GenerateSecret()
    {
        var key = KeyGeneration.GenerateRandomKey(20);
        return Base32Encoding.ToString(key);
    }

    public string GetProvisioningUri(string secret, string accountName, string issuer = "Cirrova")
    {
        var encoded = Uri.EscapeDataString(accountName);
        var encodedIssuer = Uri.EscapeDataString(issuer);
        return $"otpauth://totp/{encodedIssuer}:{encoded}?secret={secret}&issuer={encodedIssuer}&algorithm=SHA1&digits=6&period=30";
    }

    public bool Verify(string secret, string code)
    {
        if (!long.TryParse(code, out _) || code.Length != 6)
            return false;

        var keyBytes = Base32Encoding.ToBytes(secret);
        var totp = new Totp(keyBytes);
        return totp.VerifyTotp(code, out _, new VerificationWindow(previous: 1, future: 1));
    }

    public string Encrypt(string secret) => _protector.Protect(secret);

    public string Decrypt(string encryptedSecret) => _protector.Unprotect(encryptedSecret);
}
