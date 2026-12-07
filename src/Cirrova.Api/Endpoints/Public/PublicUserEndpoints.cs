using Cirrova.Api.Mapping;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Email;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicUserEndpoints
{
    internal static IEndpointRouteBuilder MapPublicUserEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/users
        v1.MapGet("/users", async (
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Json(new { error = "Only org owners may list users." }, statusCode: 403);

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var members = await orgRepo.GetMembersAsync(currentUser.OrganisationId, ct);
            var total = members.Count;
            var data = members
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => m.ToResponse())
                .ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListUsers")
        .WithSummary("List all users in the org. Requires org owner.");

        // GET /api/public/v1/users/{userId}
        v1.MapGet("/users/{userId:guid}", async (
            Guid userId,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Json(new { error = "Only org owners may view user details." }, statusCode: 403);

            var membership = await orgRepo.GetMembershipAsync(userId, currentUser.OrganisationId, ct);
            if (membership is null) return Results.NotFound();

            var user = await userRepo.GetByIdAsync(userId, ct);
            return user is null ? Results.NotFound() : Results.Ok(user.ToResponse());
        })
        .WithName("PublicGetUser")
        .WithSummary("Get user details. Requires org owner.");

        // POST /api/public/v1/users
        v1.MapPost("/users", async (
            InvitePublicUserRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IEmailService? emailService,
            IPlatformSettingsRepository platformSettingsRepo,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Json(new { error = "Only org owners may invite users." }, statusCode: 403);

            if (string.IsNullOrWhiteSpace(body.Email))
                return Results.Json(new { error = "Email is required." }, statusCode: 400);

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Json(new { error = "Organisation not found." }, statusCode: 500);

            var existingUser = await userRepo.GetByEmailAsync(body.Email.ToLowerInvariant(), ct);

            var platformSettings = await platformSettingsRepo.GetAsync(ct);
            var baseUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";

            if (existingUser is not null)
            {
                var existingMembership = await orgRepo.GetMembershipAsync(existingUser.Id, currentUser.OrganisationId, ct);
                if (existingMembership is not null)
                    return Results.Json(new { error = "User is already a member of this organisation." }, statusCode: 409);

                await orgRepo.AddMemberAsync(new OrganisationMembership
                {
                    UserId          = existingUser.Id,
                    OrganisationId  = currentUser.OrganisationId,
                    IsOwner         = false,
                    JoinedAt        = DateTime.UtcNow,
                    InvitedByUserId = currentUser.UserId
                }, ct);

                auditLogger.UserInvited(currentUser.OrganisationId, body.Email, currentUser.UserId, isNewUser: false);

                if (emailService is not null && !string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
                {
                    var inviter = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                    _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress,
                        platformSettings.EmailSenderDisplayName, org, existingUser, baseUrl,
                        inviter?.DisplayName ?? "An administrator", isNewUser: false, invitationUrl: null);
                }

                return Results.Accepted($"/api/public/v1/users/{existingUser.Id}", existingUser.ToResponse());
            }

            if (string.IsNullOrWhiteSpace(body.DisplayName))
                return Results.Json(new { error = "DisplayName is required when inviting a new user." }, statusCode: 422);

            var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert.ToBase64String(tokenBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(rawToken)));

            var invitationUrl = $"{baseUrl}/accept-invitation?token={Uri.EscapeDataString(rawToken)}";

            var newUser = new User
            {
                Id                 = Guid.NewGuid(),
                Email              = body.Email.ToLowerInvariant(),
                DisplayName        = body.DisplayName!,
                PasswordHash       = null,
                MustChangePassword = false,
                CreatedAt          = DateTime.UtcNow
            };

            await userRepo.CreateAsync(newUser, ct);
            await userRepo.SetInvitationTokenAsync(newUser.Id, tokenHash, DateTime.UtcNow.AddDays(3), ct);

            await orgRepo.AddMemberAsync(new OrganisationMembership
            {
                UserId          = newUser.Id,
                OrganisationId  = currentUser.OrganisationId,
                IsOwner         = false,
                JoinedAt        = DateTime.UtcNow,
                InvitedByUserId = currentUser.UserId
            }, ct);

            auditLogger.UserInvited(currentUser.OrganisationId, body.Email, currentUser.UserId, isNewUser: true);

            if (emailService is not null && !string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
            {
                var inviter = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress,
                    platformSettings.EmailSenderDisplayName, org, newUser, baseUrl,
                    inviter?.DisplayName ?? "An administrator", isNewUser: true, invitationUrl: invitationUrl);
            }

            return Results.Accepted($"/api/public/v1/users/{newUser.Id}", newUser.ToResponse());
        })
        .WithName("PublicInviteUser")
        .WithSummary("Invite a user to the org. Returns 202 Accepted. Requires org owner.");

        // PATCH /api/public/v1/users/{userId}
        v1.MapPatch("/users/{userId:guid}", async (
            Guid userId,
            PatchPublicUserRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Json(new { error = "Only org owners may update users." }, statusCode: 403);

            var membership = await orgRepo.GetMembershipAsync(userId, currentUser.OrganisationId, ct);
            if (membership is null) return Results.NotFound();

            if (body.IsDisabled == true && userId == currentUser.UserId)
                return Results.Json(new { error = "You cannot disable your own account." }, statusCode: 400);

            if (!string.IsNullOrWhiteSpace(body.DisplayName))
                await userRepo.UpdateDisplayNameAsync(userId, body.DisplayName.Trim(), ct);

            if (body.IsDisabled.HasValue)
                await userRepo.SetIsDisabledAsync(userId, body.IsDisabled.Value, ct);

            if (body.IsOwner.HasValue)
            {
                if (!body.IsOwner.Value)
                {
                    var members = await orgRepo.GetMembersAsync(currentUser.OrganisationId, ct);
                    if (!members.Any(m => m.IsOwner && m.UserId != userId))
                        return Results.Json(new { error = "Cannot remove owner role from the last owner." }, statusCode: 409);
                }
                await orgRepo.UpdateMemberIsOwnerAsync(userId, currentUser.OrganisationId, body.IsOwner.Value, ct);
            }

            var updated = await userRepo.GetByIdAsync(userId, ct);
            return Results.Ok(updated!.ToResponse());
        })
        .WithName("PublicUpdateUser")
        .WithSummary("Update a user's display name, owner status, or enabled state. Requires org owner.");

        // GET /api/public/v1/tenancies/{tenancyId}/users
        v1.MapGet("/tenancies/{tenancyId:guid}/users", async (
            Guid tenancyId,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!currentUser.IsOrgOwner)
            {
                var callerMembership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
                if (callerMembership?.Role != Cirrova.Core.Enums.TenancyRole.Admin)
                    return Results.Json(new { error = "Requires org owner or tenancy admin." }, statusCode: 403);
            }

            var tenancy = await tenancyRepo.GetByIdAsync(tenancyId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var members = await orgRepo.GetTenancyMembersAsync(tenancyId, ct);
            var total = members.Count;
            var data = members
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new
                {
                    userId      = m.UserId,
                    email       = m.User.Email,
                    displayName = m.User.DisplayName,
                    role        = m.Role.ToString(),
                    grantedAt   = m.GrantedAt
                })
                .ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenancyUsers")
        .WithSummary("List users attached to a specific tenancy. Requires org owner or tenancy admin.");

        return v1;
    }

    private static async Task TrySendInviteEmailAsync(
        IEmailService emailService,
        string senderAddress,
        string? senderDisplayName,
        Organisation org,
        User invitedUser,
        string baseUrl,
        string inviterName,
        bool isNewUser,
        string? invitationUrl)
    {
        try
        {
            var fromName = string.IsNullOrWhiteSpace(senderDisplayName) ? senderAddress : senderDisplayName;
            var loginUrl = $"{baseUrl}/login";

            var templateName = isNewUser ? "invite-new-user.html" : "invite-existing-user.html";
            var tokens = new Dictionary<string, string>
            {
                ["user_name"]         = invitedUser.DisplayName,
                ["inviter_name"]      = inviterName,
                ["organisation_name"] = org.Name,
                ["login_url"]         = loginUrl
            };
            if (isNewUser && invitationUrl is not null)
                tokens["invitation_url"] = invitationUrl;

            var html = EmailTemplateRenderer.Render(templateName, tokens);

            await emailService.SendAsync(senderAddress, fromName,
                invitedUser.Email, invitedUser.DisplayName,
                $"You've been invited to {org.Name} on Cirrova", html);
        }
        catch
        {
            // Best-effort
        }
    }

    public record InvitePublicUserRequest(string Email, string? DisplayName = null);

    public record PatchPublicUserRequest(
        string? DisplayName = null,
        bool? IsDisabled = null,
        bool? IsOwner = null);
}
