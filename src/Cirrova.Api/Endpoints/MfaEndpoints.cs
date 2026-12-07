using Cirrova.Api.Extensions;
using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Cirrova.Api.Endpoints;

public static class MfaEndpoints
{
    public static IEndpointRouteBuilder MapMfaEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth/mfa")
            .WithTags("MFA")
            .RequireAuthorization(AuthExtensions.InteractivePolicy);

        // GET /api/auth/mfa/status
        // Returns whether TOTP MFA is currently enabled for the authenticated user.
        group.MapGet("/status", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            return Results.Ok(new { enabled = user.TotpEnabled });
        })
        .WithName("GetMfaStatus")
        .WithSummary("Returns whether TOTP MFA is enabled for the current user");

        // POST /api/auth/mfa/setup
        // Generates a new TOTP secret and returns the provisioning URI for QR code display.
        // The secret is not yet saved — call /verify to confirm and activate it.
        group.MapPost("/setup", async (
            ICurrentUser currentUser,
            IUserRepository userRepo,
            ITotpService totpService,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            if (user.PasswordHash is null)
                return Results.BadRequest(new { error = "MFA is only available for local (password-based) accounts." });

            // Re-running setup would overwrite the secret and switch TOTP off until /verify,
            // so an active authenticator must be removed (with a valid code) first.
            if (user.TotpEnabled)
                return Results.BadRequest(new { error = "MFA is already active on this account. Remove the current authenticator first." });

            var secret = totpService.GenerateSecret();
            var uri = totpService.GetProvisioningUri(secret, user.Email);

            // Store the (unactivated) secret encrypted. TotpEnabled stays false until /verify is called.
            var encrypted = totpService.Encrypt(secret);
            await userRepo.SetTotpAsync(user.Id, encrypted, enabled: false, ct);

            return Results.Ok(new
            {
                secret,
                uri
            });
        })
        .WithName("SetupMfa")
        .WithSummary("Begin TOTP MFA setup — returns provisioning URI for QR code");

        // POST /api/auth/mfa/verify
        // Confirms that the user has scanned the QR code and can generate valid codes.
        // Activates TOTP MFA on success.
        group.MapPost("/verify", async (
            MfaVerifyRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            ITotpService totpService,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            if (user.TotpSecretEncrypted is null)
                return Results.BadRequest(new { error = "MFA setup has not been initiated. Call POST /api/auth/mfa/setup first." });

            if (user.TotpEnabled)
                return Results.BadRequest(new { error = "MFA is already active on this account." });

            var secret = totpService.Decrypt(user.TotpSecretEncrypted);
            if (!totpService.Verify(secret, body.Code))
                return Results.BadRequest(new { error = "Invalid authenticator code. Please try again." });

            await userRepo.SetTotpAsync(user.Id, user.TotpSecretEncrypted, enabled: true, ct);
            auditLogger.MfaEnrolled(user.Id, currentUser.OrganisationId);
            return Results.NoContent();
        })
        .WithName("VerifyMfaSetup")
        .WithSummary("Verify a TOTP code to complete MFA activation");

        // DELETE /api/auth/mfa
        // Disables TOTP MFA. Requires a valid TOTP code as confirmation.
        group.MapDelete("/", async (
            [FromBody] MfaVerifyRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            ITotpService totpService,
            IAuditLogger auditLogger,
            CancellationToken ct) =>
        {
            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            if (!user.TotpEnabled || user.TotpSecretEncrypted is null)
                return Results.BadRequest(new { error = "MFA is not enabled on this account." });

            var secret = totpService.Decrypt(user.TotpSecretEncrypted);
            if (!totpService.Verify(secret, body.Code))
                return Results.BadRequest(new { error = "Invalid authenticator code." });

            await userRepo.SetTotpAsync(user.Id, null, enabled: false, ct);
            auditLogger.MfaRemoved(user.Id, currentUser.OrganisationId);
            return Results.NoContent();
        })
        .WithName("DisableMfa")
        .WithSummary("Disable TOTP MFA — requires a valid authenticator code");

        return app;
    }
}
