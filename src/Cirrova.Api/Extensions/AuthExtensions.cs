using System.Text;
using Cirrova.Api.Auth;
using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Cirrova.Api.Extensions;

public static class AuthExtensions
{
    public static IServiceCollection AddCirrovaAuth(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = configuration["Jwt:Issuer"],
                    ValidAudience = configuration["Jwt:Audience"],
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!))
                };

                // MFA-pending tokens share the signing key, issuer and audience of full tokens,
                // so without this check they would authenticate against any authorised route —
                // letting a password-only caller reach /api/auth/mfa/setup or register a passkey
                // before completing the second factor. They are only valid as the request body
                // to /login/mfa. (org_pending is still refused, so a token from an older
                // multi-organisation build can never be used as a bearer token.)
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = ctx =>
                    {
                        if (ctx.Principal?.HasClaim(c => c.Type is "mfa_pending" or "org_pending") == true)
                            ctx.Fail("Pending sign-in tokens cannot be used as bearer tokens.");
                        return Task.CompletedTask;
                    }
                };
            })
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                "ApiKey", _ => { })
            .AddCookie("SsoCookie", options =>
            {
                options.Cookie.Name = ".CirrovaSSO";
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddOpenIdConnect("Entra", _ => { });

        // Register as IConfigureOptions<T> (the base interface) so OptionsFactory<T> picks it
        // up when resolving IEnumerable<IConfigureOptions<T>>. OptionsFactory then checks
        // "is IConfigureNamedOptions<T>" at runtime and calls Configure(name, options), which
        // is what we need for the named "Entra" scheme.
        // SsoOptionsConfigurator reads the platform-level Entra app config from appsettings /
        // Key Vault (Cirrova:Entra:ClientId, Entra:ClientSecret). No per-org credentials needed.
        services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, SsoOptionsConfigurator>();

        services.AddAuthorization(options =>
        {
            options.DefaultPolicy = new AuthorizationPolicyBuilder()
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme, "ApiKey")
                .RequireAuthenticatedUser()
                .Build();

            // Install-wide administration (email, infrastructure, logs, reference data).
            // Organisation owners are the administrators; API keys never qualify. Ownership
            // is re-checked against the database so a demotion takes effect immediately.
            options.AddPolicy(OrgOwnerPolicy, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser()
                .AddRequirements(new OrgOwnerRequirement()));

            options.AddPolicy("PublicApi", policy => policy
                .AddAuthenticationSchemes("ApiKey")
                .RequireAuthenticatedUser());

            // Signed-in browser sessions only — excludes API keys. Used for routes that change
            // how the account itself is authenticated (TOTP, passkeys), so a leaked API key
            // cannot be escalated into an interactive sign-in method.
            options.AddPolicy(InteractivePolicy, policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireAuthenticatedUser());
        });

        services.AddScoped<IAuthorizationHandler, OrgOwnerAuthorizationHandler>();
        services.AddScoped<SignInService>();

        var passkeyConfig = PasskeyConfiguration.FromConfiguration(configuration);
        services.AddSingleton(passkeyConfig);

        // Registered even when passkeys are not configured so endpoint parameter binding can
        // resolve IFido2 from DI; the passkey endpoints return 404 when !IsEnabled.
        services.AddFido2(options =>
        {
            options.RPID = passkeyConfig.RpId;
            options.RPName = "Cirrova";
            options.Origins = passkeyConfig.Origins;
            options.TimestampDriftTolerance = 300000;
        });

        return services;
    }

    public const string InteractivePolicy = "Interactive";
    public const string OrgOwnerPolicy = "OrgOwner";
}
