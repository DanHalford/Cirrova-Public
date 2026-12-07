# Single sign-on (OpenID Connect)

Cirrova can sign users in through any OpenID Connect provider: Microsoft Entra ID, Okta, Auth0, Keycloak, Authentik, Google Workspace and others. SSO is configured once for the whole install, under `Cirrova:Oidc`, and is off until both `Authority` and `ClientId` are set.

## How accounts are matched

SSO only signs in people who already have a Cirrova account. There is no just-in-time provisioning.

1. An organisation owner invites the user (**Organisation Settings → Users**). Tick **SSO-only account** if they should never have a password.
2. On the user's first SSO sign-in, Cirrova finds the account with the same email address and links it to the provider identity: the token's issuer (`iss`) plus subject (`sub`).
3. Later sign-ins match on issuer and subject only, so changing the email address at the provider does not break sign-in. An account linked to one identity is never re-linked to another by email.

Because the first sign-in trusts the provider's email claim, only connect a provider that controls the email addresses it asserts. By default Cirrova also requires the provider to send `email_verified: true` (see `RequireVerifiedEmail`).

## Register Cirrova with your provider

Create an OpenID Connect web application (confidential client, authorization code flow) with:

- **Redirect URI:** `{your Cirrova URL}/signin-oidc`, for example `https://cirrova.example.com/signin-oidc`
- **Scopes:** `openid profile email`

Note the client ID, the client secret and the issuer URL.

## Settings

| Setting | Default | Purpose |
| --- | --- | --- |
| `Authority` | — | Issuer URL. The discovery document is read from `{Authority}/.well-known/openid-configuration`. |
| `ClientId` | — | Client ID from your provider. |
| `ClientSecret` | — | Client secret. Supply it through an environment variable or secret store, never a committed file. |
| `DisplayName` | `Single sign-on` | Label on the sign-in button, for example `Microsoft` or `Okta`. |
| `Scopes` | `openid profile email` | Space- or comma-separated. `openid` is always included. |
| `CallbackPath` | `/signin-oidc` | Path the provider redirects back to. Must match the registered redirect URI. |
| `EmailClaim` | `email` | Claim holding the email address. |
| `NameClaim` | `name` | Claim holding the display name. |
| `RequireVerifiedEmail` | `true` | Only link accounts when the provider sends `email_verified: true`. A provider that sends `email_verified: false` is always refused. |
| `RequireHttpsMetadata` | `true` | Set `false` only for a local test provider served over plain HTTP. |

As environment variables, use double underscores: `Cirrova__Oidc__Authority`, `Cirrova__Oidc__ClientId`, `Cirrova__Oidc__ClientSecret`, and so on.

## Provider notes

**Microsoft Entra ID.** Register a single-tenant app with a web redirect URI and create a client secret. Use `Authority` = `https://login.microsoftonline.com/{tenant-id}/v2.0`. Entra ID does not send `email_verified`, so set `RequireVerifiedEmail` to `false`. Users without a mailbox have no `email` claim; for them, set `EmailClaim` to `preferred_username` (their sign-in name) and invite them by that address.

**Okta.** Create an OIDC web app integration. Use your org or custom authorization server as `Authority`, for example `https://example.okta.com` or `https://example.okta.com/oauth2/default`.

**Keycloak.** Create a confidential OpenID Connect client in your realm. Use `Authority` = `https://keycloak.example.com/realms/{realm}`.

**Google Workspace.** Create an OAuth client of type *Web application*. Use `Authority` = `https://accounts.google.com`. Any Google account can authenticate, but only invited users can sign in to Cirrova.

## MFA

Cirrova's own TOTP and passkeys are for local accounts. For SSO users, MFA is the identity provider's job, and an SSO sign-in satisfies the organisation's **Require MFA** setting.
