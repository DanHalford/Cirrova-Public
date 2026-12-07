using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Licensing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace Cirrova.Infrastructure.Licensing;

/// <summary>
/// Singleton service that reads the platform licence on startup, verifies the ES256
/// signature, and exposes the parsed claims for runtime use.
///
/// Token resolution order (first non-empty value wins):
///   1. <c>Cirrova:Licence:Token</c> — raw JWT stored directly in config / Key Vault
///   2. <c>Cirrova:Licence:FilePath</c> — path to a <c>.lic</c> file on disk
///
/// Public key resolution order (first non-empty value wins):
///   1. <c>Cirrova:Licence:PublicKey</c> — inline PEM in config (useful in development)
///   2. <c>Cirrova:Licence:PublicKeyPath</c> — path to a PEM file on disk
///   3. <see cref="EmbeddedLicenceKey.PublicKeyPem"/> — key baked into the assembly at build time
/// </summary>
public sealed class LicenceService : ILicenceService
{
    public LicenceStatus Status { get; }
    public LicenceClaims? Claims { get; }
    public string? LicenceSource { get; }
    public bool? IsKeyVaultSource { get; }

    public LicenceService(IConfiguration configuration, ILogger<LicenceService> logger)
    {
        var tokenDirect   = configuration["Cirrova:Licence:Token"];
        var filePath      = configuration["Cirrova:Licence:FilePath"];
        var publicKeyPem  = configuration["Cirrova:Licence:PublicKey"];
        var publicKeyPath = configuration["Cirrova:Licence:PublicKeyPath"];

        // Resolve token — Key Vault / inline value takes precedence over file path
        string token;
        if (!string.IsNullOrWhiteSpace(tokenDirect))
        {
            token             = tokenDirect.Trim();
            LicenceSource     = "Key Vault / Configuration";
            IsKeyVaultSource  = true;
        }
        else if (!string.IsNullOrWhiteSpace(filePath))
        {
            LicenceSource    = filePath;
            IsKeyVaultSource = false;
            try
            {
                token = File.ReadAllText(filePath).Trim();
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to read licence file from {Path}.", filePath);
                Status = LicenceStatus.FileReadError;
                return;
            }
        }
        else
        {
            logger.LogWarning(
                "No licence configured. Set Cirrova:Licence:Token (recommended) or " +
                "Cirrova:Licence:FilePath. Running without a licence.");
            Status = LicenceStatus.NotConfigured;
            return;
        }

        // Resolve public key — inline config → file path → embedded constant
        if (string.IsNullOrWhiteSpace(publicKeyPem) && !string.IsNullOrWhiteSpace(publicKeyPath))
        {
            try
            {
                publicKeyPem = File.ReadAllText(publicKeyPath);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to read licence public key from {Path}.", publicKeyPath);
                Status = LicenceStatus.Invalid;
                return;
            }
        }

        if (string.IsNullOrWhiteSpace(publicKeyPem) && !string.IsNullOrWhiteSpace(EmbeddedLicenceKey.PublicKeyPem))
            publicKeyPem = EmbeddedLicenceKey.PublicKeyPem;

        if (string.IsNullOrWhiteSpace(publicKeyPem))
        {
            logger.LogWarning(
                "No licence public key available. Set Cirrova:Licence:PublicKey, " +
                "Cirrova:Licence:PublicKeyPath, or populate EmbeddedLicenceKey.PublicKeyPem. " +
                "Running without a licence.");
            Status = LicenceStatus.NotConfigured;
            return;
        }

        try
        {
            var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(publicKeyPem);

            var securityKey = new ECDsaSecurityKey(ecdsa);
            var handler     = new JwtSecurityTokenHandler();

            // Validate signature and issuer; skip lifetime so we can distinguish
            // Expired from Invalid and still surface claims for both states.
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidIssuer      = "Cirrova",
                ValidateIssuer   = true,
                ValidateAudience = false,
                ValidateLifetime = false,
                IssuerSigningKey = securityKey,
                ValidAlgorithms  = [SecurityAlgorithms.EcdsaSha256],
            }, out var validatedToken);

            Claims = ParseClaims((JwtSecurityToken)validatedToken, principal);

            if (Claims.ExpiresAt is null)
            {
                // No exp claim — perpetual licence
                Status = LicenceStatus.Valid;
                logger.LogInformation(
                    "Licence loaded: LicensedTo={LicensedTo}, Expires=Perpetual, Status={Status}.",
                    Claims.LicensedTo, Status);
            }
            else
            {
                Status = Claims.ExpiresAt.Value < DateTime.UtcNow
                    ? LicenceStatus.Expired
                    : LicenceStatus.Valid;
                logger.LogInformation(
                    "Licence loaded: LicensedTo={LicensedTo}, Expires={ExpiresAt:yyyy-MM-dd}, Status={Status}.",
                    Claims.LicensedTo, Claims.ExpiresAt.Value, Status);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Licence validation failed — the signature may be invalid or the file is corrupt.");
            Status = LicenceStatus.Invalid;
        }
    }

    private static LicenceClaims ParseClaims(JwtSecurityToken jwt, ClaimsPrincipal principal)
    {
        static int? ParseCount(string? value) =>
            string.IsNullOrEmpty(value) || value.Equals("unlimited", StringComparison.OrdinalIgnoreCase)
                ? null
                : int.TryParse(value, out var n) ? n : null;

        static bool ParseBool(ClaimsPrincipal p, string type) =>
            "true".Equals(p.FindFirstValue(type), StringComparison.OrdinalIgnoreCase);

        // jwt.ValidTo == DateTime.MinValue when no exp claim is present (perpetual licence)
        DateTime? expiresAt = jwt.ValidTo == DateTime.MinValue ? null : jwt.ValidTo;

        return new LicenceClaims
        {
            LicenceId    = jwt.Id,
            LicensedTo   = jwt.Subject,
            IssuedAt     = jwt.IssuedAt,
            ExpiresAt    = expiresAt,
            MaxResources = ParseCount(principal.FindFirstValue("cirrova:resources")),
            MaxTenancies = ParseCount(principal.FindFirstValue("cirrova:tenancies")),
            IsMultiOrg   = ParseBool(principal, "cirrova:multi_org"),
            IsWhiteLabel = ParseBool(principal, "cirrova:white_label"),
        };
    }
}
