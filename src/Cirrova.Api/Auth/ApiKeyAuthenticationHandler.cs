using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cirrova.Api.Auth;

public class ApiKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IUserRepository userRepository,
    IOrganisationRepository organisationRepository,
    IAuditLogger auditLogger)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string ApiKeyHeader = "X-Api-Key";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyHeader, out var headerValues))
            return AuthenticateResult.NoResult();

        var rawKey = headerValues.FirstOrDefault();
        if (string.IsNullOrEmpty(rawKey))
            return AuthenticateResult.NoResult();

        var keyPrefix = rawKey.Length >= 12 ? rawKey[..12] : rawKey;
        var path = Request.Path.Value ?? "";

        var keyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey)));
        var apiKey = await userRepository.GetApiKeyByHashAsync(keyHash, Context.RequestAborted);

        if (apiKey is null || apiKey.IsRevoked)
        {
            auditLogger.ApiKeyAuthFailed(keyPrefix, apiKey is null ? "not found" : "revoked", path);
            return AuthenticateResult.Fail("Invalid API key.");
        }

        if (apiKey.ExpiresAt.HasValue && apiKey.ExpiresAt.Value < DateTime.UtcNow)
        {
            auditLogger.ApiKeyAuthFailed(keyPrefix, "expired", path);
            return AuthenticateResult.Fail("API key has expired.");
        }

        await userRepository.UpdateApiKeyLastUsedAsync(apiKey.Id, Context.RequestAborted);

        auditLogger.ApiKeyUsed(apiKey.Id, keyPrefix, apiKey.OrganisationId, path);

        var membership = await organisationRepository.GetMembershipAsync(
            apiKey.UserId, apiKey.OrganisationId, Context.RequestAborted);
        var isOwner = membership?.IsOwner ?? false;

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, apiKey.UserId.ToString()),
            new Claim("org_id", apiKey.OrganisationId.ToString()),
            new Claim("org_owner", isOwner ? "true" : "false"),
        };

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);

        return AuthenticateResult.Success(ticket);
    }
}
