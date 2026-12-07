using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Responses;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Api.Auth;

/// <summary>Authentication methods a sign-in can complete with. Embedded in org-pending tokens and audit events.</summary>
public static class SignInMethods
{
    public const string Password = "password";
    public const string Totp = "totp";
    public const string Sso = "sso";
    public const string Passkey = "passkey";

    /// <summary>
    /// Methods that satisfy an organisation's MFA requirement. SSO is included because the
    /// identity provider owns MFA for those accounts (Cirrova TOTP setup is local-only).
    /// </summary>
    public static bool SatisfiesMfa(string method) => method is Totp or Passkey or Sso;

    /// <summary>Methods that involved the account password, and so are subject to a forced password change.</summary>
    public static bool UsedPassword(string method) => method is Password or Totp;
}

public enum SignInFailure
{
    None,
    Unauthorized,
    Forbidden
}

public sealed record SignInOutcome(AuthResponse? Response, SignInFailure Failure)
{
    public static SignInOutcome Success(AuthResponse response) => new(response, SignInFailure.None);
    public static readonly SignInOutcome Unauthorized = new(null, SignInFailure.Unauthorized);
    public static readonly SignInOutcome Forbidden = new(null, SignInFailure.Forbidden);

    public IResult ToResult() => Failure switch
    {
        SignInFailure.Unauthorized => Results.Unauthorized(),
        SignInFailure.Forbidden => Results.Forbid(),
        _ => Results.Ok(Response)
    };
}

/// <summary>
/// Everything that happens after a user's identity has been verified, whatever the method:
/// organisation selection, platform-admin-only tokens, forced password change, organisation
/// MFA enforcement, audit logging and token issue. Callers verify the credential (and any
/// second factor) first, then hand the user here.
/// </summary>
public sealed class SignInService(
    IUserRepository userRepo,
    IOrganisationRepository orgRepo,
    ITokenService tokenService,
    IAuditLogger auditLogger,
    IBeaconWebhookService beaconWebhook)
{
    /// <param name="user">The user whose credential has been verified.</param>
    /// <param name="method">One of <see cref="SignInMethods"/>.</param>
    /// <param name="organisationId">The organisation to sign in to, when the caller has already chosen one.</param>
    public async Task<SignInOutcome> CompleteAsync(
        User user,
        string method,
        Guid? organisationId,
        CancellationToken ct)
    {
        if (user.IsDisabled)
        {
            auditLogger.UserLoginFailed(user.Email, "account disabled");
            return SignInOutcome.Unauthorized;
        }

        var memberships = await orgRepo.GetMembershipsForUserAsync(user.Id, ct);

        // Platform admins with no org memberships get a restricted token for admin operations only.
        if (memberships.Count == 0)
        {
            if (!user.IsPlatformAdmin)
            {
                auditLogger.UserLoginFailed(user.Email, "no organisation membership");
                return SignInOutcome.Forbidden;
            }

            await userRepo.UpdateLastLoginAsync(user.Id, ct);
            auditLogger.UserLoggedIn(user.Id, user.Email, Guid.Empty, method);
            var adminToken = tokenService.IssuePlatformAdminToken(user);
            return SignInOutcome.Success(new AuthResponse
            {
                Status = "ok",
                Token = adminToken.Token,
                ExpiresAt = adminToken.ExpiresAt,
                User = user.ToResponse()
            });
        }

        OrganisationMembership membership;
        if (organisationId.HasValue)
        {
            var match = memberships.FirstOrDefault(m => m.OrganisationId == organisationId.Value);
            if (match is null)
            {
                auditLogger.UserLoginFailed(user.Email, "specified organisation not accessible");
                return SignInOutcome.Forbidden;
            }
            membership = match;
        }
        else if (memberships.Count > 1)
        {
            // Multiple orgs and no selection — require the client to choose. The method is
            // carried in the token so select-org applies the same rules on the way back in.
            var orgPending = tokenService.IssueOrgPendingToken(user, method);
            return SignInOutcome.Success(new AuthResponse
            {
                Status = "org_selection_required",
                OrgPendingToken = orgPending.Token,
                ExpiresAt = orgPending.ExpiresAt,
                User = user.ToResponse(),
                Organisations = memberships.Select(m => m.Organisation.ToSummaryResponse(m.IsOwner)).ToList()
            });
        }
        else
        {
            membership = memberships[0];
        }

        var org = membership.Organisation;

        // Must change password — issue full token so they can call change-password, but don't set LastLoginAt yet
        if (user.MustChangePassword && SignInMethods.UsedPassword(method))
        {
            auditLogger.UserLoggedIn(user.Id, user.Email, org.Id, method);
            var result = tokenService.IssueToken(user, org, membership.IsOwner);
            return SignInOutcome.Success(result.ToAuthResponse(user, org, membership.IsOwner, status: "must_change_password"));
        }

        // Org enforces MFA and this is a returning user who signed in without a second factor.
        // user.LastLoginAt is the value loaded before this sign-in, so first logins are let through.
        if (org.EnforceMfa && !SignInMethods.SatisfiesMfa(method) && user.LastLoginAt is not null)
        {
            // A registered passkey already satisfies MFA — send them back to use it rather
            // than issuing a token and asking them to set up an authenticator app.
            if (await userRepo.HasPasskeysAsync(user.Id, ct))
            {
                auditLogger.UserLoginFailed(user.Email, "organisation requires MFA; passkey sign-in required");
                return SignInOutcome.Success(new AuthResponse
                {
                    Status = "passkey_required",
                    User = user.ToResponse()
                });
            }

            await userRepo.UpdateLastLoginAsync(user.Id, ct);
            auditLogger.UserLoggedIn(user.Id, user.Email, org.Id, method);
            var result = tokenService.IssueToken(user, org, membership.IsOwner);
            return SignInOutcome.Success(result.ToAuthResponse(user, org, membership.IsOwner, status: "mfa_setup_required"));
        }

        await userRepo.UpdateLastLoginAsync(user.Id, ct);
        auditLogger.UserLoggedIn(user.Id, user.Email, org.Id, method);
        if (membership.IsOwner)
            _ = beaconWebhook.SendAdminLoginAsync(org.Id, user.Email, CancellationToken.None);
        var tokenResult = tokenService.IssueToken(user, org, membership.IsOwner);
        return SignInOutcome.Success(tokenResult.ToAuthResponse(user, org, membership.IsOwner));
    }
}
