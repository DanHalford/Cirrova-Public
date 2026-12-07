using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cirrova.Api.Auth;
using Cirrova.Api.Extensions;
using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Api.Models.Responses;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Cirrova.Api.Endpoints;

public static class AuthEndpoints
{
    /// <summary>Optional secret required by first-run setup (<c>POST /api/auth/register</c>).</summary>
    internal const string SetupTokenKey = "Cirrova:Setup:Token";

    private static bool SetupTokenMatches(string expected, string? supplied) =>
        supplied is not null &&
        System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(expected.Trim()),
            System.Text.Encoding.UTF8.GetBytes(supplied.Trim()));

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth")
            .WithTags("Auth");

        // GET /api/auth/setup
        // Whether first-run setup is still needed (no organisation yet), and whether it needs the
        // Cirrova:Setup:Token. Reveals nothing else.
        group.MapGet("/setup", async (
            IOrganisationRepository orgRepo,
            IConfiguration configuration,
            CancellationToken ct) => Results.Ok(new
            {
                required      = !await orgRepo.AnyExistsAsync(ct),
                tokenRequired = !string.IsNullOrWhiteSpace(configuration[SetupTokenKey]),
            }))
        .WithName("GetSetupStatus")
        .WithSummary("Whether first-run setup is still needed")
        .AllowAnonymous();

        // POST /api/auth/register
        // First-run setup — creates the install's single organisation and its owner account.
        // Returns 409 once the organisation exists, so it can only ever be used once. When
        // Cirrova:Setup:Token is configured the request must carry it, so nobody else can claim
        // a newly exposed install first.
        group.MapPost("/register", async (
            RegisterRequest body,
            IConfiguration configuration,
            IUserRepository userRepo,
            IOrganisationRepository orgRepo,
            IPasswordHasher hasher,
            ITokenService tokenService,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email) ||
                string.IsNullOrWhiteSpace(body.Password) ||
                string.IsNullOrWhiteSpace(body.DisplayName) ||
                string.IsNullOrWhiteSpace(body.OrganisationName))
                return Results.BadRequest(new { error = "Email, Password, DisplayName, and OrganisationName are all required." });

            if (body.Password.Length < 12)
                return Results.BadRequest(new { error = "Password must be at least 12 characters." });

            var setupToken = configuration[SetupTokenKey];
            if (!string.IsNullOrWhiteSpace(setupToken) && !SetupTokenMatches(setupToken, body.SetupToken))
                return Results.Json(new { error = "The setup token is missing or incorrect." }, statusCode: StatusCodes.Status403Forbidden);

            if (await orgRepo.AnyExistsAsync(ct))
                return Results.Conflict(new { error = "An organisation already exists. Registration is disabled." });

            var slug = System.Text.RegularExpressions.Regex
                .Replace(body.OrganisationName.ToLowerInvariant().Replace(' ', '-'), @"[^a-z0-9\-]", "")
                .Trim('-');

            var org = await orgRepo.CreateAsync(new Cirrova.Core.Models.Identity.Organisation
            {
                Id        = Guid.NewGuid(),
                Name      = body.OrganisationName.Trim(),
                Slug      = slug,
                CreatedAt = DateTime.UtcNow
            }, ct);

            var user = await userRepo.CreateAsync(new Cirrova.Core.Models.Identity.User
            {
                Id              = Guid.NewGuid(),
                Email           = body.Email.Trim().ToLowerInvariant(),
                DisplayName     = body.DisplayName.Trim(),
                PasswordHash    = hasher.Hash(body.Password),
                CreatedAt       = DateTime.UtcNow
            }, ct);

            await orgRepo.AddMemberAsync(new Cirrova.Core.Models.Identity.OrganisationMembership
            {
                UserId         = user.Id,
                OrganisationId = org.Id,
                IsOwner        = true,
                JoinedAt       = DateTime.UtcNow
            }, ct);

            await userRepo.UpdateLastLoginAsync(user.Id, ct);
            auditLogger.OrganisationCreated(org.Id, org.Name, user.Id);

            var tokenResult = tokenService.IssueToken(user, org, isOwner: true);
            return Results.Ok(tokenResult.ToAuthResponse(user, org, isOwner: true));
        })
        .WithName("Register")
        .WithSummary("Bootstrap — create the first organisation and owner account")
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitingExtensions.AnonymousAuthPolicy);

        // POST /api/auth/identify
        // Returns which authentication methods are available for the given email.
        // Always returns 200 — never reveals whether the account exists.
        group.MapPost("/identify", async (
            IdentifyRequest body,
            IUserRepository userRepo,
            OidcConfiguration oidc,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email))
                return Results.Ok(new { canUsePassword = true, canUseSso = false });

            var user = await userRepo.GetByEmailAsync(body.Email.Trim().ToLowerInvariant(), ct);

            if (user is null || user.IsDisabled)
                return Results.Ok(new { canUsePassword = true, canUseSso = false });

            var canUsePassword = user.PasswordHash is not null;
            var canUseSso = oidc.IsEnabled;

            return Results.Ok(new { canUsePassword, canUseSso });
        })
        .WithName("Identify")
        .WithSummary("Return available authentication methods for an email address")
        .AllowAnonymous();

        // POST /api/auth/login
        group.MapPost("/login", async (
            LoginRequest body,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ITokenService tokenService,
            IAuditLogger auditLogger,
            SignInService signIn,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByEmailAsync(body.Email, ct);

            if (user is null || user.PasswordHash is null || !hasher.Verify(body.Password, user.PasswordHash))
            {
                auditLogger.UserLoginFailed(body.Email, user is null ? "unknown account" : "invalid password");
                return Results.Unauthorized();
            }

            if (user.IsDisabled)
            {
                auditLogger.UserLoginFailed(body.Email, "account disabled");
                return Results.Unauthorized();
            }

            // MFA required — must be checked before org selection (and before the platform-admin
            // path) so no caller can bypass TOTP by omitting OrganisationId or having no orgs.
            // After TOTP, /login/mfa completes the sign-in.
            if (user.TotpEnabled)
            {
                var mfaToken = tokenService.IssueMfaPendingToken(user);
                return Results.Ok(new AuthResponse
                {
                    Status = "mfa_required",
                    MfaToken = mfaToken.Token,
                    ExpiresAt = mfaToken.ExpiresAt,
                    User = user.ToResponse()
                });
            }

            var outcome = await signIn.CompleteAsync(user, SignInMethods.Password, ct);
            return outcome.ToResult();
        })
        .WithName("Login")
        .WithSummary("Log in with email and password");

        // POST /api/auth/login/mfa
        // Completes the login flow when the user has TOTP enabled.
        group.MapPost("/login/mfa", async (
            MfaLoginRequest body,
            IUserRepository userRepo,
            ITotpService totpService,
            IAuditLogger auditLogger,
            SignInService signIn,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            // Validate the MFA pending token manually
            var userId = ValidateMfaPendingToken(body.MfaToken, configuration);
            if (userId is null)
            {
                auditLogger.UserLoginFailed("(unknown)", "invalid MFA pending token");
                return Results.Unauthorized();
            }

            var user = await userRepo.GetByIdAsync(userId.Value, ct);
            if (user is null || !user.TotpEnabled || user.TotpSecretEncrypted is null)
            {
                auditLogger.UserLoginFailed("(unknown)", "invalid or inapplicable MFA pending token");
                return Results.Unauthorized();
            }

            var secret = totpService.Decrypt(user.TotpSecretEncrypted);
            if (!totpService.Verify(secret, body.Code))
            {
                auditLogger.UserLoginFailed(user.Email, "invalid TOTP code");
                return Results.BadRequest(new { error = "Invalid authenticator code." });
            }

            var outcome = await signIn.CompleteAsync(user, SignInMethods.Totp, ct);
            return outcome.ToResult();
        })
        .WithName("LoginMfa")
        .WithSummary("Complete login with a TOTP authenticator code");

        // GET /api/auth/me
        group.MapGet("/me", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            return user is null ? Results.NotFound() : Results.Ok(user.ToResponse());
        })
        .WithName("GetCurrentUser")
        .WithSummary("Get the currently authenticated user")
        .RequireAuthorization();

        // GET /api/auth/api-keys
        group.MapGet("/api-keys", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            var keys = await userRepo.GetApiKeysAsync(currentUser.UserId, ct);
            return Results.Ok(keys.Select(k => k.ToResponse()).ToList());
        })
        .WithName("GetApiKeys")
        .WithSummary("List API keys for the current user")
        .RequireAuthorization();

        // POST /api/auth/api-keys
        group.MapPost("/api-keys", async (
            CreateApiKeyRequest body,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest(new { error = "Name is required." });

            var keyBytes = RandomNumberGenerator.GetBytes(32);
            var rawKey = $"cirr_{Convert.ToBase64String(keyBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=')}";
            var keyHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawKey)));

            var apiKey = new ApiKey
            {
                Id = Guid.NewGuid(),
                UserId = currentUser.UserId,
                OrganisationId = currentUser.OrganisationId,
                Name = body.Name,
                KeyHash = keyHash,
                KeyPrefix = rawKey[..12],
                ExpiresAt = body.ExpiresAt,
                CreatedAt = DateTime.UtcNow
            };

            await userRepo.CreateApiKeyAsync(apiKey, ct);
            auditLogger.ApiKeyCreated(apiKey.Id, apiKey.KeyPrefix, apiKey.Name, currentUser.OrganisationId, currentUser.UserId);
            return Results.Created($"/api/auth/api-keys/{apiKey.Id}", apiKey.ToCreatedResponse(rawKey));
        })
        .WithName("CreateApiKey")
        .WithSummary("Create an API key — the full key is shown only once")
        .RequireAuthorization();

        // DELETE /api/auth/api-keys/{id}
        group.MapDelete("/api-keys/{id:guid}", async (
            Guid id,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            var key = await userRepo.RevokeApiKeyAsync(id, currentUser.UserId, ct);
            if (key is not null)
                auditLogger.ApiKeyRevoked(key.Id, key.KeyPrefix, key.Name, currentUser.OrganisationId, currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("RevokeApiKey")
        .WithSummary("Revoke an API key")
        .RequireAuthorization();

        // PATCH /api/auth/me
        group.MapPatch("/me", async (
            UpdateProfileRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.DisplayName))
                return Results.BadRequest(new { error = "Display name is required." });

            await userRepo.UpdateDisplayNameAsync(currentUser.UserId, body.DisplayName.Trim(), ct);
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            return user is null ? Results.NotFound() : Results.Ok(user.ToResponse());
        })
        .WithName("UpdateProfile")
        .WithSummary("Update the current user's display name")
        .RequireAuthorization();

        // PATCH /api/auth/me/preferences
        // Scoped to currentUser.UserId — no path ID, so there is no cross-organisation
        // surface here: a caller can only ever read or write their own row.
        group.MapPatch("/me/preferences", async (
            UpdatePreferencesRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            if (body.TimeZoneId is not null)
            {
                var timeZoneId = body.TimeZoneId.Trim();

                if (timeZoneId.Length == 0)
                {
                    await userRepo.UpdateTimeZoneAsync(currentUser.UserId, null, ct);
                }
                else
                {
                    if (timeZoneId.Length > 100 || !IsKnownTimeZone(timeZoneId))
                        return Results.BadRequest(new { error = "Unrecognised time zone." });

                    await userRepo.UpdateTimeZoneAsync(currentUser.UserId, timeZoneId, ct);
                }
            }

            if (body.WeeklyDigestEnabled is { } digestEnabled)
                await userRepo.SetWeeklyDigestEnabledAsync(currentUser.UserId, digestEnabled, ct);

            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            return user is null ? Results.NotFound() : Results.Ok(user.ToResponse());
        })
        .WithName("UpdatePreferences")
        .WithSummary("Update the current user's time zone and communication preferences")
        .RequireAuthorization();

        // POST /api/auth/me/digest-preview
        // Sends the weekly digest to the caller immediately so they can see what it looks
        // like. Content is built for the caller's own memberships only.
        group.MapPost("/me/digest-preview", async (
            ICurrentUser currentUser,
            IWeeklyDigestService digestService,
            CancellationToken ct) =>
        {
            var sent = await digestService.SendPreviewAsync(currentUser.UserId, ct);
            return sent == 0
                ? Results.Problem("No digest could be sent. Email delivery may not be configured on this instance.", statusCode: 503)
                : Results.Ok(new { sent });
        })
        .WithName("SendDigestPreview")
        .WithSummary("Send the weekly digest to the current user immediately")
        .RequireAuthorization();

        // POST /api/auth/change-password
        group.MapPost("/change-password", async (
            ChangePasswordRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            if (user.PasswordHash is null)
                return Results.BadRequest(new { error = "This account uses SSO and does not have a password." });

            if (!hasher.Verify(body.CurrentPassword, user.PasswordHash))
                return Results.BadRequest(new { error = "Current password is incorrect." });

            if (string.IsNullOrWhiteSpace(body.NewPassword) || body.NewPassword.Length < 12)
                return Results.BadRequest(new { error = "New password must be at least 12 characters." });

            await userRepo.UpdatePasswordHashAsync(currentUser.UserId, hasher.Hash(body.NewPassword), ct);

            // Clear the must-change-password flag and record the login
            if (user.MustChangePassword)
            {
                await userRepo.SetMustChangePasswordAsync(currentUser.UserId, false, ct);
                await userRepo.UpdateLastLoginAsync(currentUser.UserId, ct);
            }

            return Results.NoContent();
        })
        .WithName("ChangePassword")
        .WithSummary("Change the current user's password")
        .RequireAuthorization();

        // GET /api/auth/me/memberships
        group.MapGet("/me/memberships", async (
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var orgMemberships = await orgRepo.GetMembershipsForUserAsync(currentUser.UserId, ct);
            var tenancyMemberships = await orgRepo.GetTenancyMembershipsForUserAsync(currentUser.UserId, cancellationToken: ct);

            return Results.Ok(new
            {
                organisations = orgMemberships.Select(m => new
                {
                    id = m.OrganisationId,
                    name = m.Organisation.Name,
                    isOwner = m.IsOwner,
                    hasLogo = m.Organisation.LogoData is not null,
                    joinedAt = m.JoinedAt
                }),
                tenancies = tenancyMemberships.Select(m => new
                {
                    tenancyId = m.TenancyId,
                    tenancyName = m.Tenancy.Name,
                    role = m.Role.ToString(),
                    grantedAt = m.GrantedAt
                })
            });
        })
        .WithName("GetMemberships")
        .WithSummary("Get the current user's organisation and tenancy memberships")
        .RequireAuthorization();

        // GET /api/auth/sso/status
        // Whether install-wide OpenID Connect SSO is configured, and the sign-in button label.
        group.MapGet("/sso/status", (OidcConfiguration oidc) =>
            Results.Ok(new { enabled = oidc.IsEnabled, displayName = oidc.IsEnabled ? oidc.DisplayName : null }))
        .WithName("SsoStatus")
        .WithSummary("Returns whether OpenID Connect single sign-on is configured")
        .AllowAnonymous();

        // GET /api/auth/sso/login
        group.MapGet("/sso/login", (OidcConfiguration oidc) =>
        {
            if (!oidc.IsEnabled)
                return Results.NotFound();

            var props = new AuthenticationProperties { RedirectUri = "/api/auth/sso/finalize" };
            return Results.Challenge(props, [OidcConfiguration.SchemeName]);
        })
        .WithName("SsoLogin")
        .WithSummary("Start single sign-on with the configured OpenID Connect provider")
        .AllowAnonymous();

        // GET /api/auth/sso/finalize
        // The OIDC handler redirects here after validating the provider's response (issuer,
        // signature, nonce, PKCE). Maps the provider identity to an existing member: by the
        // linked issuer + subject, or on first sign-in by verified email. Never creates users.
        group.MapGet("/sso/finalize", async (
            HttpContext httpContext,
            OidcConfiguration oidc,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            SignInService signIn,
            CancellationToken ct) =>
        {
            if (!oidc.IsEnabled)
                return Results.NotFound();

            var result = await httpContext.AuthenticateAsync("SsoCookie");
            await httpContext.SignOutAsync("SsoCookie");
            if (!result.Succeeded || result.Principal is null)
                return Results.Redirect("/login?error=sso_failed");

            var principal = result.Principal;
            var subject = principal.FindFirstValue("sub");
            var issuer  = principal.FindFirstValue("iss");
            var email   = principal.FindFirstValue(oidc.EmailClaim)?.Trim().ToLowerInvariant();

            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(issuer))
                return Results.Redirect("/login?error=sso_missing_claims");

            var user = await userRepo.GetByExternalIdentityAsync(issuer, subject, ct);

            if (user is null)
            {
                // First SSO sign-in: link to the invited account with the same email address.
                if (string.IsNullOrWhiteSpace(email))
                    return Results.Redirect("/login?error=sso_missing_claims");

                var emailVerified = principal.FindFirstValue("email_verified");
                var verified = string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase);
                if (!verified && (oidc.RequireVerifiedEmail ||
                                  string.Equals(emailVerified, "false", StringComparison.OrdinalIgnoreCase)))
                {
                    auditLogger.UserLoginFailed(email, "SSO: provider did not verify the email address");
                    return Results.Redirect("/login?error=sso_email_unverified");
                }

                user = await userRepo.GetByEmailAsync(email, ct);
                if (user is null)
                {
                    auditLogger.UserLoginFailed(email, "SSO: no matching account");
                    return Results.Redirect("/login?error=sso_no_account");
                }

                // An account already linked to a different identity is never re-linked by email.
                if (!await userRepo.LinkExternalIdentityAsync(user.Id, issuer, subject, ct))
                {
                    auditLogger.UserLoginFailed(email, "SSO: account is linked to a different identity");
                    return Results.Redirect("/login?error=sso_no_account");
                }
            }

            if (user.IsDisabled)
            {
                auditLogger.UserLoginFailed(user.Email, "Account disabled");
                return Results.Redirect("/login?error=account_disabled");
            }

            var outcome = await signIn.CompleteAsync(user, SignInMethods.Sso, ct);
            if (outcome.Response is not { } authResponse)
                return Results.Redirect("/login?error=sso_no_org");

            var json = JsonSerializer.Serialize(authResponse, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            httpContext.Response.Cookies.Append(".CirrovaAuthPending", json, new CookieOptions
            {
                HttpOnly = false,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Strict,
                MaxAge = TimeSpan.FromMinutes(2)
            });

            return Results.Redirect("/sso-complete");
        })
        .WithName("SsoFinalize")
        .WithSummary("Complete single sign-on after the OpenID Connect provider redirects back")
        .AllowAnonymous();

        // POST /api/auth/forgot-password
        group.MapPost("/forgot-password", async (
            ForgotPasswordRequest body,
            IUserRepository userRepo,
            IPlatformSettingsRepository platformSettingsRepo,
            IEmailService? emailService,
            ILoggerFactory loggerFactory,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var logger = loggerFactory.CreateLogger("Cirrova.Auth.ForgotPassword");

            // Always return 204 — never reveal whether the email exists.
            if (string.IsNullOrWhiteSpace(body.Email))
                return Results.NoContent();

            logger.LogInformation("Password reset requested for {Email}", body.Email);

            var user = await userRepo.GetByEmailAsync(body.Email, ct);
            if (user is null)
            {
                logger.LogWarning("Password reset: no account found for {Email}", body.Email);
                return Results.NoContent();
            }
            if (user.PasswordHash is null)
            {
                logger.LogWarning("Password reset: account {Email} has no password (SSO-only)", body.Email);
                return Results.NoContent();
            }
            if (user.IsDisabled)
            {
                logger.LogWarning("Password reset: account {Email} is disabled", body.Email);
                return Results.NoContent();
            }

            // Generate a cryptographically random token.
            var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert.ToBase64String(tokenBytes)
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(rawToken)));

            var expiresAt = DateTime.UtcNow.AddHours(1);
            await userRepo.SetPasswordResetTokenAsync(user.Id, tokenHash, expiresAt, ct);

            if (emailService is not null)
            {
                var platformSettings = await platformSettingsRepo.GetAsync(ct);

                if (!string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
                {
                    try
                    {
                        var req = httpContext.Request;
                        var resetUrl = $"{req.Scheme}://{req.Host}/reset-password?token={Uri.EscapeDataString(rawToken)}";

                        var fromName = string.IsNullOrWhiteSpace(platformSettings.EmailSenderDisplayName)
                            ? platformSettings.EmailSenderAddress
                            : platformSettings.EmailSenderDisplayName;

                        var html = Cirrova.Infrastructure.Email.EmailTemplateRenderer.Render(
                            "forgot-password.html",
                            new Dictionary<string, string>
                            {
                                ["user_name"] = user.DisplayName,
                                ["email"]     = user.Email,
                                ["reset_url"] = resetUrl
                            });

                        await emailService.SendAsync(
                            platformSettings.EmailSenderAddress,
                            fromName,
                            user.Email,
                            user.DisplayName,
                            "Reset your Cirrova password",
                            html,
                            cancellationToken: ct);

                        logger.LogInformation("Password reset email sent to {Email}, subject: Reset your Cirrova password", user.Email);
                    }
                    catch (Exception ex)
                    {
                        logger.LogError(ex, "Failed to send password reset email to {Email}", user.Email);
                        // Best-effort — token is already stored; don't expose email errors.
                    }
                }
                else
                {
                    logger.LogWarning("Password reset requested for {Email} but no sender address is configured", user.Email);
                }
            }

            return Results.NoContent();
        })
        .WithName("ForgotPassword")
        .WithSummary("Request a self-service password reset email");

        // POST /api/auth/reset-password
        group.MapPost("/reset-password", async (
            ResetPasswordRequest body,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Token) || string.IsNullOrWhiteSpace(body.NewPassword))
                return Results.BadRequest(new { error = "Token and new password are required." });

            if (body.NewPassword.Length < 12)
                return Results.BadRequest(new { error = "Password must be at least 12 characters." });

            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(body.Token)));

            var user = await userRepo.GetByPasswordResetTokenHashAsync(tokenHash, ct);

            if (user is null || user.PasswordResetTokenExpiresAt is null
                || user.PasswordResetTokenExpiresAt < DateTime.UtcNow)
            {
                return Results.BadRequest(new { error = "This reset link is invalid or has expired." });
            }

            await userRepo.UpdatePasswordHashAsync(user.Id, hasher.Hash(body.NewPassword), ct);
            await userRepo.ClearPasswordResetTokenAsync(user.Id, ct);

            return Results.NoContent();
        })
        .WithName("ResetPassword")
        .WithSummary("Complete a self-service password reset using a token from email");

        // GET /api/auth/accept-invitation?token=...
        group.MapGet("/accept-invitation", async (
            string token,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(token))
                return Results.BadRequest(new { error = "Token is required." });

            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(token)));

            var user = await userRepo.GetByInvitationTokenHashAsync(tokenHash, ct);

            if (user is null || user.InvitationTokenExpiresAt is null
                || user.InvitationTokenExpiresAt < DateTime.UtcNow)
            {
                return Results.BadRequest(new { error = "This invitation link is invalid or has expired." });
            }

            return Results.Ok(new { user.DisplayName, user.Email });
        })
        .WithName("AcceptInvitationInfo")
        .WithSummary("Validate an invitation token and return the invitee's name and email")
        .AllowAnonymous();

        // POST /api/auth/accept-invitation
        group.MapPost("/accept-invitation", async (
            AcceptInvitationRequest body,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Token) || string.IsNullOrWhiteSpace(body.NewPassword))
                return Results.BadRequest(new { error = "Token and new password are required." });

            if (body.NewPassword.Length < 12)
                return Results.BadRequest(new { error = "Password must be at least 12 characters." });

            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(body.Token)));

            var user = await userRepo.GetByInvitationTokenHashAsync(tokenHash, ct);

            if (user is null || user.InvitationTokenExpiresAt is null
                || user.InvitationTokenExpiresAt < DateTime.UtcNow)
            {
                return Results.BadRequest(new { error = "This invitation link is invalid or has expired." });
            }

            await userRepo.UpdatePasswordHashAsync(user.Id, hasher.Hash(body.NewPassword), ct);
            await userRepo.ClearInvitationTokenAsync(user.Id, ct);

            return Results.NoContent();
        })
        .WithName("AcceptInvitation")
        .WithSummary("Set a password and activate an invited account")
        .AllowAnonymous();

        return app;
    }

    /// <summary>
    /// Validates a pending JWT and returns the user ID it contains, or null if invalid.
    /// </summary>
    private static Guid? ValidatePendingToken(string token, string requiredClaim, IConfiguration configuration)
    {
        try
        {
            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!));

            var handler = new JwtSecurityTokenHandler();
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = key,
                ValidateIssuer = true,
                ValidIssuer = configuration["Jwt:Issuer"],
                ValidateAudience = true,
                ValidAudience = configuration["Jwt:Audience"],
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out _);

            if (principal.FindFirstValue(requiredClaim) != "true") return null;

            var sub = principal.FindFirstValue(JwtRegisteredClaimNames.Sub)
                   ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);

            return Guid.TryParse(sub, out var id) ? id : null;
        }
        catch
        {
            return null;
        }
    }

    private static Guid? ValidateMfaPendingToken(string token, IConfiguration configuration) =>
        ValidatePendingToken(token, "mfa_pending", configuration);

    /// <summary>
    /// True if this host can resolve the given time zone id. Browsers report IANA ids
    /// (e.g. <c>Europe/London</c>), which .NET resolves on Windows as well as Linux.
    /// </summary>
    private static bool IsKnownTimeZone(string timeZoneId)
    {
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return false;
        }
    }
}

internal record IdentifyRequest(string Email);
