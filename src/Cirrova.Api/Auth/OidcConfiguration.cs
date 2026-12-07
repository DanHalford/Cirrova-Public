namespace Cirrova.Api.Auth;

/// <summary>
/// Install-wide single sign-on through any OpenID Connect provider (Entra ID, Okta, Auth0,
/// Keycloak, Authentik, Google Workspace and so on), read from <c>Cirrova:Oidc</c>.
/// SSO is enabled when both <see cref="Authority"/> and <see cref="ClientId"/> are set.
/// </summary>
/// <remarks>
/// SSO only signs in existing members: an owner invites a user first, and their first SSO
/// sign-in links the provider identity to the account with the same email address. There is
/// no just-in-time provisioning.
/// </remarks>
public sealed class OidcConfiguration
{
    public const string SectionName = "Cirrova:Oidc";
    public const string SchemeName = "Oidc";

    /// <summary>The provider's issuer URL; its discovery document is read from <c>/.well-known/openid-configuration</c>.</summary>
    public string Authority { get; private init; } = string.Empty;
    public string ClientId { get; private init; } = string.Empty;
    public string? ClientSecret { get; private init; }

    /// <summary>Label for the sign-in button, e.g. "Microsoft" or "Okta".</summary>
    public string DisplayName { get; private init; } = "Single sign-on";

    public IReadOnlyList<string> Scopes { get; private init; } = ["openid", "profile", "email"];

    /// <summary>Path the provider redirects back to. Register <c>{AppUrl}{CallbackPath}</c> with the provider.</summary>
    public string CallbackPath { get; private init; } = "/signin-oidc";

    /// <summary>Claim holding the user's email address. Entra ID users without a mailbox may need <c>preferred_username</c>.</summary>
    public string EmailClaim { get; private init; } = "email";

    public string NameClaim { get; private init; } = "name";

    /// <summary>
    /// When true (the default), an email is only trusted for linking an account if the provider
    /// asserts <c>email_verified = true</c>. Set false for providers that never send the claim
    /// but control email addresses themselves (Entra ID does not send it).
    /// </summary>
    public bool RequireVerifiedEmail { get; private init; } = true;

    public bool RequireHttpsMetadata { get; private init; } = true;

    public bool IsEnabled => Authority.Length > 0 && ClientId.Length > 0;

    public static OidcConfiguration FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var defaults = new OidcConfiguration();

        string Read(string key, string fallback) =>
            string.IsNullOrWhiteSpace(section[key]) ? fallback : section[key]!.Trim();

        var scopes = Read("Scopes", string.Join(' ', defaults.Scopes))
            .Split([' ', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
        if (!scopes.Contains("openid"))
            scopes.Insert(0, "openid");

        return new OidcConfiguration
        {
            Authority            = Read("Authority", string.Empty).TrimEnd('/'),
            ClientId             = Read("ClientId", string.Empty),
            ClientSecret         = string.IsNullOrWhiteSpace(section["ClientSecret"]) ? null : section["ClientSecret"],
            DisplayName          = Read("DisplayName", defaults.DisplayName),
            Scopes               = scopes,
            CallbackPath         = Read("CallbackPath", defaults.CallbackPath),
            EmailClaim           = Read("EmailClaim", defaults.EmailClaim),
            NameClaim            = Read("NameClaim", defaults.NameClaim),
            RequireVerifiedEmail = section.GetValue("RequireVerifiedEmail", defaults.RequireVerifiedEmail),
            RequireHttpsMetadata = section.GetValue("RequireHttpsMetadata", defaults.RequireHttpsMetadata),
        };
    }
}
