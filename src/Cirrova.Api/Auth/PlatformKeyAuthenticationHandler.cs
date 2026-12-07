using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cirrova.Api.Auth;

public class PlatformKeyAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    private const string ApiKeyHeader = "X-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyHeader, out var headerValues))
            return Task.FromResult(AuthenticateResult.NoResult());

        var rawKey = headerValues.FirstOrDefault();
        if (string.IsNullOrEmpty(rawKey))
            return Task.FromResult(AuthenticateResult.NoResult());

        var platformKey = configuration["Cirrova:Platform:ApiKey"];
        if (string.IsNullOrWhiteSpace(platformKey) ||
            !CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(rawKey),
                Encoding.UTF8.GetBytes(platformKey)))
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid platform key."));
        }

        var claims = new[] { new Claim("platform_key", "true") };
        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name);

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
