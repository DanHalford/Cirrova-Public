using System.Text.Json;
using Cirrova.Api.Auth;
using Cirrova.Api.Extensions;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Fido2NetLib;
using Fido2NetLib.Objects;
using Microsoft.AspNetCore.DataProtection;

namespace Cirrova.Api.Endpoints;

/// <summary>
/// WebAuthn passkey registration, management and sign-in.
///
/// Each ceremony is two calls: an options call that returns the WebAuthn options plus an opaque
/// <c>state</c>, and a completion call that sends the browser's credential back with that state.
/// The state is the original options (holding the challenge) protected with DataProtection and
/// a five-minute lifetime, so no server-side session is needed and any instance can complete
/// the ceremony. Registration state is also bound to the user who requested it.
/// </summary>
public static class PasskeyEndpoints
{
    private const string RegistrationPurpose = "Cirrova.Passkeys.Registration";
    private const string AssertionPurpose = "Cirrova.Passkeys.Assertion";
    private static readonly TimeSpan CeremonyLifetime = TimeSpan.FromMinutes(5);

    public static IEndpointRouteBuilder MapPasskeyEndpoints(this IEndpointRouteBuilder app)
    {
        // ── Management (signed-in browser session only) ──────────────────────────
        // Every route is scoped to currentUser.UserId: the repository matches the passkey ID
        // and the owning user together, so a caller can never see or change another user's
        // credentials, in any organisation. Unmatched IDs return 404.
        var manage = app.MapGroup("/api/auth/passkeys")
            .WithTags("Passkeys")
            .RequireAuthorization(AuthExtensions.InteractivePolicy);

        // GET /api/auth/passkeys
        manage.MapGet("/", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            var passkeys = await userRepo.GetPasskeysAsync(currentUser.UserId, ct);
            return Results.Ok(passkeys.Select(ToResponse).ToList());
        })
        .WithName("GetPasskeys")
        .WithSummary("List the current user's passkeys");

        // POST /api/auth/passkeys/register/options
        manage.MapPost("/register/options", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IFido2 fido2,
            PasskeyConfiguration passkeyConfig,
            IDataProtectionProvider dataProtection,
            CancellationToken ct) =>
        {
            if (!passkeyConfig.IsEnabled) return Results.NotFound();

            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            // Entra users get passkeys through Entra itself; Cirrova passkeys are for local accounts.
            if (user.PasswordHash is null)
                return Results.BadRequest(new { error = "Passkeys are only available for local (password-based) accounts." });

            var existing = await userRepo.GetPasskeysAsync(user.Id, ct);

            var options = fido2.RequestNewCredential(new RequestNewCredentialParams
            {
                User = new Fido2User
                {
                    Id = user.Id.ToByteArray(),
                    Name = user.Email,
                    DisplayName = user.DisplayName
                },
                ExcludeCredentials = existing
                    .Select(p => new PublicKeyCredentialDescriptor(p.CredentialId))
                    .ToList(),
                AuthenticatorSelection = new AuthenticatorSelection
                {
                    // Discoverable, so the passkey can sign in without an email being typed;
                    // user verification required, so the passkey counts as MFA on its own.
                    ResidentKey = ResidentKeyRequirement.Required,
                    UserVerification = UserVerificationRequirement.Required
                },
                AttestationPreference = AttestationConveyancePreference.None
            });

            var optionsJson = options.ToJson();
            var state = Protect(dataProtection, RegistrationPurpose, new CeremonyState(user.Id, optionsJson));
            return Results.Ok(new { state, options = ParseJson(optionsJson) });
        })
        .WithName("BeginPasskeyRegistration")
        .WithSummary("Begin registering a passkey — returns WebAuthn creation options");

        // POST /api/auth/passkeys/register
        manage.MapPost("/register", async (
            CompletePasskeyRegistrationRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IFido2 fido2,
            PasskeyConfiguration passkeyConfig,
            IDataProtectionProvider dataProtection,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            if (!passkeyConfig.IsEnabled) return Results.NotFound();

            var state = Unprotect(dataProtection, RegistrationPurpose, body.State);
            if (state is null || state.UserId != currentUser.UserId)
                return Results.BadRequest(new { error = "This passkey request has expired. Please try again." });

            var name = string.IsNullOrWhiteSpace(body.Name) ? "Passkey" : body.Name.Trim();
            if (name.Length > 100)
                return Results.BadRequest(new { error = "Name must be 100 characters or fewer." });

            var attestation = Deserialize<AuthenticatorAttestationRawResponse>(body.Credential);
            if (attestation is null)
                return Results.BadRequest(new { error = "Invalid passkey response." });

            RegisteredPublicKeyCredential credential;
            try
            {
                credential = await fido2.MakeNewCredentialAsync(new MakeNewCredentialParams
                {
                    AttestationResponse = attestation,
                    OriginalOptions = CredentialCreateOptions.FromJson(state.OptionsJson),
                    IsCredentialIdUniqueToUserCallback = async (args, token) =>
                        !await userRepo.PasskeyCredentialExistsAsync(args.CredentialId, token)
                }, ct);
            }
            catch (Fido2VerificationException ex)
            {
                return Results.BadRequest(new { error = $"Passkey could not be verified: {ex.Message}" });
            }

            var passkey = await userRepo.CreatePasskeyAsync(new UserPasskey
            {
                Id = Guid.NewGuid(),
                UserId = currentUser.UserId,
                CredentialId = credential.Id,
                PublicKey = credential.PublicKey,
                SignCount = credential.SignCount,
                AaGuid = credential.AaGuid,
                Transports = credential.Transports is { Length: > 0 } transports
                    ? string.Join(',', transports.Select(t => t.ToString().ToLowerInvariant()))
                    : null,
                IsBackupEligible = credential.IsBackupEligible,
                IsBackedUp = credential.IsBackedUp,
                AttestationFormat = credential.AttestationFormat ?? "none",
                Name = name,
                CreatedAt = DateTime.UtcNow
            }, ct);

            auditLogger.PasskeyRegistered(currentUser.UserId, currentUser.OrganisationId, passkey.Id, passkey.Name);
            return Results.Created($"/api/auth/passkeys/{passkey.Id}", ToResponse(passkey));
        })
        .WithName("CompletePasskeyRegistration")
        .WithSummary("Complete passkey registration with the browser's attestation response");

        // PATCH /api/auth/passkeys/{id}
        manage.MapPatch("/{id:guid}", async (
            Guid id,
            RenamePasskeyRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            var name = body.Name?.Trim();
            if (string.IsNullOrEmpty(name))
                return Results.BadRequest(new { error = "Name is required." });
            if (name.Length > 100)
                return Results.BadRequest(new { error = "Name must be 100 characters or fewer." });

            var passkey = await userRepo.RenamePasskeyAsync(id, currentUser.UserId, name, ct);
            return passkey is null ? Results.NotFound() : Results.Ok(ToResponse(passkey));
        })
        .WithName("RenamePasskey")
        .WithSummary("Rename one of the current user's passkeys");

        // DELETE /api/auth/passkeys/{id}
        manage.MapDelete("/{id:guid}", async (
            Guid id,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            var passkey = await userRepo.DeletePasskeyAsync(id, currentUser.UserId, ct);
            if (passkey is null) return Results.NotFound();

            auditLogger.PasskeyRemoved(currentUser.UserId, currentUser.OrganisationId, passkey.Id, passkey.Name);
            return Results.NoContent();
        })
        .WithName("DeletePasskey")
        .WithSummary("Remove one of the current user's passkeys");

        // ── Sign-in (anonymous) ──────────────────────────────────────────────────
        var signInGroup = app.MapGroup("/api/auth/login/passkey")
            .WithTags("Auth")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingExtensions.AnonymousAuthPolicy);

        // POST /api/auth/login/passkey/options
        // No allow-list: the browser offers any discoverable Cirrova passkey on this device,
        // so the endpoint reveals nothing about which accounts exist.
        signInGroup.MapPost("/options", (
            IFido2 fido2,
            PasskeyConfiguration passkeyConfig,
            IDataProtectionProvider dataProtection) =>
        {
            if (!passkeyConfig.IsEnabled) return Results.NotFound();

            var options = fido2.GetAssertionOptions(new GetAssertionOptionsParams
            {
                AllowedCredentials = [],
                UserVerification = UserVerificationRequirement.Required
            });

            var optionsJson = options.ToJson();
            var state = Protect(dataProtection, AssertionPurpose, new CeremonyState(null, optionsJson));
            return Results.Ok(new { state, options = ParseJson(optionsJson) });
        })
        .WithName("BeginPasskeyLogin")
        .WithSummary("Begin passkey sign-in — returns WebAuthn request options");

        // POST /api/auth/login/passkey
        signInGroup.MapPost("/", async (
            PasskeyLoginRequest body,
            IUserRepository userRepo,
            IFido2 fido2,
            PasskeyConfiguration passkeyConfig,
            IDataProtectionProvider dataProtection,
            IAuditLogger auditLogger,
            SignInService signIn,
            CancellationToken ct) =>
        {
            if (!passkeyConfig.IsEnabled) return Results.NotFound();

            var state = Unprotect(dataProtection, AssertionPurpose, body.State);
            if (state is null)
                return Results.BadRequest(new { error = "This sign-in request has expired. Please try again." });

            var assertion = Deserialize<AuthenticatorAssertionRawResponse>(body.Credential);
            if (assertion?.RawId is not { Length: > 0 } credentialId)
                return Results.BadRequest(new { error = "Invalid passkey response." });

            // Unscoped lookup is correct here — the caller is anonymous. Ownership is proved by
            // the signature below and the user-handle check, not by this lookup.
            var passkey = await userRepo.GetPasskeyByCredentialIdAsync(credentialId, ct);
            if (passkey is null)
            {
                auditLogger.UserLoginFailed("(passkey)", "unknown passkey");
                return Results.Unauthorized();
            }

            VerifyAssertionResult verified;
            try
            {
                verified = await fido2.MakeAssertionAsync(new MakeAssertionParams
                {
                    AssertionResponse = assertion,
                    OriginalOptions = AssertionOptions.FromJson(state.OptionsJson),
                    StoredPublicKey = passkey.PublicKey,
                    StoredSignatureCounter = (uint)passkey.SignCount,
                    IsUserHandleOwnerOfCredentialIdCallback = (args, _) => Task.FromResult(
                        args.UserHandle is { Length: 16 } handle &&
                        new Guid(handle) == passkey.UserId &&
                        args.CredentialId.AsSpan().SequenceEqual(passkey.CredentialId))
                }, ct);
            }
            catch (Fido2VerificationException ex)
            {
                auditLogger.UserLoginFailed($"(user:{passkey.UserId})", $"passkey verification failed: {ex.Message}");
                return Results.Unauthorized();
            }

            await userRepo.RecordPasskeyUseAsync(passkey.Id, verified.SignCount, verified.IsBackedUp, ct);

            var user = await userRepo.GetByIdAsync(passkey.UserId, ct);
            if (user is null)
            {
                auditLogger.UserLoginFailed($"(user:{passkey.UserId})", "user not found");
                return Results.Unauthorized();
            }

            var outcome = await signIn.CompleteAsync(user, SignInMethods.Passkey, body.OrganisationId, ct);
            return outcome.ToResult();
        })
        .WithName("PasskeyLogin")
        .WithSummary("Complete passkey sign-in with the browser's assertion response");

        return app;
    }

    private static object ToResponse(UserPasskey p) => new
    {
        id = p.Id,
        name = p.Name,
        createdAt = p.CreatedAt,
        lastUsedAt = p.LastUsedAt,
        isBackedUp = p.IsBackedUp,
        transports = p.Transports?.Split(',') ?? []
    };

    private sealed record CeremonyState(Guid? UserId, string OptionsJson);

    private static string Protect(IDataProtectionProvider provider, string purpose, CeremonyState state) =>
        provider.CreateProtector(purpose)
            .ToTimeLimitedDataProtector()
            .Protect(JsonSerializer.Serialize(state), CeremonyLifetime);

    private static CeremonyState? Unprotect(IDataProtectionProvider provider, string purpose, string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        try
        {
            var json = provider.CreateProtector(purpose)
                .ToTimeLimitedDataProtector()
                .Unprotect(token);
            return JsonSerializer.Deserialize<CeremonyState>(json);
        }
        catch
        {
            return null;
        }
    }

    // Fido2 types carry their own converters (base64url byte arrays, WebAuthn enum names), so
    // they are (de)serialised with default options rather than the app's HTTP JSON options.
    private static T? Deserialize<T>(JsonElement element) where T : class
    {
        try
        {
            return element.ValueKind == JsonValueKind.Object
                ? JsonSerializer.Deserialize<T>(element.GetRawText())
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonElement ParseJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.Clone();
    }
}

internal record CompletePasskeyRegistrationRequest(string State, string? Name, JsonElement Credential);
internal record RenamePasskeyRequest(string? Name);
internal record PasskeyLoginRequest(string State, JsonElement Credential, Guid? OrganisationId);
