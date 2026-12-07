using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Cirrova.Api.Auth;

/// <summary>
/// Configures the "Entra" OIDC scheme from platform-level settings in appsettings / Key Vault.
/// Uses a single multi-tenant Entra app registration (authority = common) so every organisation
/// can authenticate through it — no per-org client credentials are required.
/// </summary>
public class SsoOptionsConfigurator(IConfiguration configuration)
    : IConfigureNamedOptions<OpenIdConnectOptions>
{
    // Called by the framework for the unnamed default options — not relevant here.
    public void Configure(OpenIdConnectOptions options) { }

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != "Entra") return;

        options.SignInScheme = "SsoCookie";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.CallbackPath = "/signin-microsoft";
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = true;

        var clientId = configuration["Cirrova:Entra:ClientId"];
        var clientSecret = configuration["Cirrova:Entra:ClientSecret"];

        if (string.IsNullOrWhiteSpace(clientId))
        {
            // Platform not configured — set placeholders so OIDC options validation passes.
            // The login endpoint gates on Cirrova:Entra:ClientId before issuing a challenge.
            options.ClientId = "not-configured";
            options.Authority = "https://login.microsoftonline.com/common/v2.0";
            return;
        }

        options.Authority = "https://login.microsoftonline.com/common/v2.0";
        options.ClientId = clientId;
        options.ClientSecret = clientSecret;

        // Issuer validation is disabled because the issuer varies per tenant in multi-tenant mode.
        // We validate the tenant ourselves in the finalize endpoint by checking the 'tid' claim
        // against the organisation's registered Entra tenant ID.
        options.TokenValidationParameters = new TokenValidationParameters
        {
            NameClaimType = "name",
            RoleClaimType = "roles",
            ValidateIssuer = false
        };
    }
}
