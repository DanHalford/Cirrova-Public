using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Cirrova.Api.Auth;

/// <summary>
/// Configures the <see cref="OidcConfiguration.SchemeName"/> OpenID Connect scheme from the
/// install-wide <see cref="OidcConfiguration"/>. Uses the authorization code flow with PKCE;
/// the token issuer is validated against the provider's discovery document.
/// </summary>
public sealed class OidcOptionsConfigurator(OidcConfiguration oidc)
    : IConfigureNamedOptions<OpenIdConnectOptions>
{
    // Called by the framework for the unnamed default options — not relevant here.
    public void Configure(OpenIdConnectOptions options) { }

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (name != OidcConfiguration.SchemeName) return;

        options.SignInScheme = "SsoCookie";
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.UsePkce = true;
        options.SaveTokens = false;
        options.GetClaimsFromUserInfoEndpoint = true;
        // Keep the provider's claim names (sub, email, name) rather than mapping them to
        // WS-Federation URIs, so the configured claim names work as written.
        options.MapInboundClaims = false;

        if (!oidc.IsEnabled)
        {
            // SSO not configured — set placeholders so options validation passes. The login
            // endpoint returns 404 before any challenge is issued, so these are never used.
            options.ClientId = "not-configured";
            options.Authority = "https://localhost/not-configured";
            return;
        }

        options.Authority = oidc.Authority;
        options.ClientId = oidc.ClientId;
        options.ClientSecret = oidc.ClientSecret;
        options.CallbackPath = oidc.CallbackPath;
        options.RequireHttpsMetadata = oidc.RequireHttpsMetadata;

        options.Scope.Clear();
        foreach (var scope in oidc.Scopes)
            options.Scope.Add(scope);

        options.TokenValidationParameters.NameClaimType = oidc.NameClaim;
        options.TokenValidationParameters.ValidateIssuer = true;

        // Keep the validated "iss" claim (removed by default): accounts are linked to the
        // issuer + subject pair. Also carry the configured claims and email_verified across
        // from the userinfo response when the provider only sends them there.
        options.ClaimActions.Remove("iss");
        options.ClaimActions.MapUniqueJsonKey(oidc.EmailClaim, oidc.EmailClaim);
        options.ClaimActions.MapUniqueJsonKey(oidc.NameClaim, oidc.NameClaim);
        options.ClaimActions.MapUniqueJsonKey("email_verified", "email_verified");
    }
}
