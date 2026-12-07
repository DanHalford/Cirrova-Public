using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace Cirrova.Api.Endpoints;

public static class OrganisationEndpoints
{
    public static IEndpointRouteBuilder MapOrganisationEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/organisations")
            .WithTags("Organisations")
            .RequireAuthorization();

        // GET /api/organisations — platform admin only, lists all organisations.
        group.MapGet("/", async (
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsPlatformAdmin)
                return Results.Forbid();

            var orgs = await orgRepo.GetAllAsync(ct);
            return Results.Ok(orgs.Select(o => new { o.Id, o.Name, o.Slug, o.CreatedAt }));
        })
        .WithName("ListOrganisations")
        .WithSummary("Platform admin: list all organisations");

        // POST /api/organisations — platform admin only, creates a new organisation.
        group.MapPost("/", async (
            CreateOrganisationRequest body,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IConfiguration configuration,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            if (!currentUser.IsPlatformAdmin)
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest(new { error = "Organisation name is required." });

            var slug = System.Text.RegularExpressions.Regex
                .Replace(body.Name.ToLowerInvariant().Replace(' ', '-'), @"[^a-z0-9\-]", "")
                .Trim('-');

            // Assign a schedule slot by spreading orgs evenly across the collection interval.
            // Slot index = existingOrgCount % totalSlots; offset = slotIndex * granularityMinutes.
            var intervalHours    = int.TryParse(configuration["Cirrova:SnapshotSchedule:IntervalHours"],    out var ih) ? ih : 6;
            var granularityMins  = int.TryParse(configuration["Cirrova:SnapshotSchedule:SlotGranularityMinutes"], out var gm) ? gm : 1;
            var totalSlots       = (intervalHours * 60) / Math.Max(1, granularityMins);
            var existingOrgCount = await orgRepo.CountAsync(ct);
            var scheduleOffset   = (existingOrgCount % totalSlots) * granularityMins;

            var org = await orgRepo.CreateAsync(new Organisation
            {
                Id                    = Guid.NewGuid(),
                Name                  = body.Name.Trim(),
                Slug                  = slug,
                CreatedAt             = DateTime.UtcNow,
                ScheduleIntervalHours = intervalHours,
                ScheduleOffsetMinutes = scheduleOffset
            }, ct);

            auditLogger.OrganisationCreated(org.Id, org.Name, currentUser.UserId);
            _ = beaconWebhook.SendOrganisationSignedUpAsync(org.Id, org.Name, source: null, country: null, plan: null, CancellationToken.None);
            return Results.Created($"/api/organisations/{org.Id}", new { org.Id, org.Name, org.Slug, org.CreatedAt });
        })
        .WithName("CreateOrganisation")
        .WithSummary("Platform admin: create a new organisation");

        // GET /api/organisations/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            // Platform admins can view any organisation; regular users must be members.
            if (!currentUser.IsPlatformAdmin)
            {
                var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (membership is null) return Results.Forbid();
            }

            return Results.Ok(org.ToResponse());
        })
        .WithName("GetOrganisation")
        .WithSummary("Get an organisation by ID");

        // GET /api/organisations/{id}/licence
        group.MapGet("/{id:guid}/licence", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            if (!currentUser.IsPlatformAdmin)
            {
                var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (membership is null) return Results.Forbid();
            }

            var now = DateTime.UtcNow;
            var isExpired = org.SaasLicenceExpiresAt.HasValue && org.SaasLicenceExpiresAt.Value < now;

            DateTime? gracePeriodEndsAt = isExpired
                ? org.SaasIsTrial
                    ? org.SaasLicenceExpiresAt!.Value.AddDays(7)
                    : org.SaasLicenceExpiresAt!.Value.AddDays(30)
                : null;

            // Fall back to TrialStartedAt + 7 days if no explicit expiry is recorded
            DateTime? effectiveTrialExpiry = org.SaasLicenceExpiresAt
                ?? (org.SaasTrialStartedAt.HasValue ? org.SaasTrialStartedAt.Value.AddDays(7) : null);

            int? trialDaysRemaining = org.SaasIsTrial && effectiveTrialExpiry.HasValue && !isExpired
                ? Math.Max(0, (int)Math.Ceiling((effectiveTrialExpiry.Value - now).TotalDays))
                : null;

            return Results.Ok(new
            {
                licenceLevel       = org.SaasLicenceLevel.ToString(),
                isTrial            = org.SaasIsTrial,
                trialDaysRemaining,
                licenceStartedAt   = org.SaasIsTrial ? org.SaasTrialStartedAt : null,
                licenceExpiresAt   = org.SaasLicenceExpiresAt,
                isExpired,
                gracePeriodEndsAt,
            });
        })
        .WithName("GetOrganisationLicence")
        .WithSummary("Get the current licence status for an organisation");

        // GET /api/organisations/{id}/upgrade-token — org owner only.
        // Generates a short-lived signed JWT for the cirrova.io upgrade portal.
        group.MapGet("/{id:guid}/upgrade-token", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            if (!currentUser.IsPlatformAdmin)
            {
                var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (membership is null || !membership.IsOwner) return Results.Forbid();
            }

            var apiKey = configuration["Cirrova:Platform:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return Results.Problem("Upgrade portal is not configured.", statusCode: 503);

            var now = DateTimeOffset.UtcNow;

            var key         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(apiKey));
            var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, id.ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            };

            var token = new JwtSecurityToken(
                claims: claims,
                expires: now.AddSeconds(3600).UtcDateTime,
                signingCredentials: credentials);

            var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
            var websiteUrl  = (configuration["Cirrova:WebsiteUrl"] ?? "https://cirrova.io").TrimEnd('/');
            var upgradeUrl  = $"{websiteUrl}/upgrade?token={Uri.EscapeDataString(tokenString)}";

            return Results.Ok(new { token = tokenString, upgradeUrl });
        })
        .WithName("GetOrganisationUpgradeToken")
        .WithSummary("Generate a short-lived upgrade token for the cirrova.io upgrade portal (org owner only)");

        // PATCH /api/organisations/{id}
        group.MapPatch("/{id:guid}", async (
            Guid id,
            UpdateOrganisationRequest body,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null || !callerMembership.IsOwner)
                return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            if (body.DefaultCurrency is not null)
            {
                if (body.DefaultCurrency.Length != 3)
                    return Results.BadRequest(new { error = "Currency must be a 3-character ISO 4217 code." });

                org.DefaultCurrency = body.DefaultCurrency.ToUpperInvariant();
            }

            var originalEnforceMfa = org.EnforceMfa;
            if (body.EnforceMfa.HasValue)
                org.EnforceMfa = body.EnforceMfa.Value;

            await orgRepo.UpdateAsync(org, ct);

            if (body.EnforceMfa.HasValue && body.EnforceMfa.Value != originalEnforceMfa)
                auditLogger.OrganisationMfaEnforcementChanged(id, org.EnforceMfa, currentUser.UserId);

            return Results.Ok(org.ToResponse());
        })
        .WithName("UpdateOrganisation")
        .WithSummary("Update organisation settings");

        // GET /api/organisations/{id}/logo — unauthenticated; serves the logo image bytes.
        group.MapGet("/{id:guid}/logo", async (
            Guid id,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var logo = await orgRepo.GetLogoAsync(id, ct);
            if (logo is null) return Results.NotFound();

            return Results.File(logo.Value.Data, logo.Value.MediaType,
                enableRangeProcessing: false,
                lastModified: null,
                entityTag: new Microsoft.Net.Http.Headers.EntityTagHeaderValue(
                    $"\"{Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(logo.Value.Data))}\""));
        })
        .WithName("GetOrganisationLogo")
        .WithSummary("Serve the organisation logo image")
        .AllowAnonymous();

        // PUT /api/organisations/{id}/logo — org owner only; accepts multipart/form-data.
        group.MapPut("/{id:guid}/logo", async (
            Guid id,
            IFormFile file,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner)
                return Results.Forbid();

            if (file.Length == 0)
                return Results.BadRequest(new { error = "No file provided." });

            if (file.Length > 512 * 1024)
                return Results.BadRequest(new { error = "Logo must be under 512 KB." });

            var mediaType = file.ContentType?.ToLowerInvariant();
            if (mediaType is not ("image/png" or "image/jpeg" or "image/gif" or "image/webp" or "image/svg+xml"))
                return Results.BadRequest(new { error = "Only PNG, JPEG, GIF, WebP, and SVG images are accepted." });

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, ct);
            var bytes = ms.ToArray();

            await orgRepo.UpdateLogoAsync(id, bytes, mediaType, ct);
            auditLogger.OrganisationLogoChanged(id, "Uploaded", currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("UploadOrganisationLogo")
        .WithSummary("Upload or replace the organisation logo (org owner only)")
        .DisableAntiforgery();

        // DELETE /api/organisations/{id}/logo — org owner only.
        group.MapDelete("/{id:guid}/logo", async (
            Guid id,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner)
                return Results.Forbid();

            await orgRepo.ClearLogoAsync(id, ct);
            auditLogger.OrganisationLogoChanged(id, "Deleted", currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("DeleteOrganisationLogo")
        .WithSummary("Remove the organisation logo (org owner only)");

        // POST /api/organisations/{id}/members
        group.MapPost("/{id:guid}/members", async (
            Guid id,
            InviteUserRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IEmailService? emailService,
            IPlatformSettingsRepository platformSettingsRepo,
            HttpContext httpContext,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            // Platform admins can invite to any org without being a member.
            // Org owners and tenancy admins can invite within their org.
            OrganisationMembership? callerMembership = null;
            if (!currentUser.IsPlatformAdmin)
            {
                callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (callerMembership is null) return Results.Forbid();

                if (!callerMembership.IsOwner)
                {
                    var tenancyMemberships = await orgRepo.GetTenancyMembershipsForUserAsync(currentUser.UserId, id, ct);
                    if (!tenancyMemberships.Any(m => m.Role == Cirrova.Core.Enums.TenancyRole.Admin))
                        return Results.Forbid();
                }
            }

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            // If the org has no members yet, the first user added becomes the owner automatically.
            var existingMembers = await orgRepo.GetMembersAsync(id, ct);
            var isFirstMember = existingMembers.Count == 0;

            var existingUser = await userRepo.GetByEmailAsync(body.Email, ct);

            // Fetch email settings now while the scoped DbContext is still alive.
            // The TrySendInviteEmailAsync tasks are fire-and-forget; by the time they run
            // the request scope (and its DbContext) will have been disposed.
            var platformSettings = await platformSettingsRepo.GetAsync(ct);
            var baseUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";

            if (existingUser is not null)
            {
                var existingMembership = await orgRepo.GetMembershipAsync(existingUser.Id, id, ct);
                if (existingMembership is not null)
                    return Results.Conflict(new { error = "User is already a member of this organisation." });

                await orgRepo.AddMemberAsync(new OrganisationMembership
                {
                    UserId = existingUser.Id,
                    OrganisationId = id,
                    IsOwner = isFirstMember,
                    JoinedAt = DateTime.UtcNow,
                    InvitedByUserId = currentUser.UserId
                }, ct);

                auditLogger.UserInvited(id, body.Email, currentUser.UserId, isNewUser: false);
                var inviterForExisting = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress, platformSettings.EmailSenderDisplayName,
                    org, existingUser, baseUrl,
                    inviterName: inviterForExisting?.DisplayName ?? "An administrator",
                    isNewUser: false, isSSoOnly: false, invitationUrl: null, auditLogger: auditLogger);
                if (isFirstMember)
                {
                    var (ownerFirst, ownerLast) = SplitDisplayName(existingUser.DisplayName);
                    _ = beaconWebhook.SendOwnerAssignedAsync(id, ownerFirst, ownerLast, existingUser.Email, CancellationToken.None);
                }
                else
                {
                    var (addedFirst, addedLast) = SplitDisplayName(existingUser.DisplayName);
                    _ = beaconWebhook.SendUserAddedAsync(id, existingUser.Email, addedFirst, addedLast, CancellationToken.None);
                }

                return Results.Ok(existingUser.ToResponse());
            }

            if (string.IsNullOrWhiteSpace(body.DisplayName))
                return Results.UnprocessableEntity(new { error = "DisplayName is required when inviting a new user." });

            // For local accounts, generate a time-limited invitation token so the user
            // can set their own password rather than receiving a temporary one by email.
            string? invitationUrl = null;
            if (!body.SsoOnly)
            {
                var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
                var rawToken = Convert.ToBase64String(tokenBytes)
                    .Replace('+', '-').Replace('/', '_').TrimEnd('=');
                var tokenHash = Convert.ToBase64String(
                    System.Security.Cryptography.SHA256.HashData(
                        System.Text.Encoding.UTF8.GetBytes(rawToken)));

                invitationUrl = $"{baseUrl}/accept-invitation?token={Uri.EscapeDataString(rawToken)}";

                var newUser = new User
                {
                    Id = Guid.NewGuid(),
                    Email = body.Email.ToLowerInvariant(),
                    DisplayName = body.DisplayName!,
                    PasswordHash = null,
                    MustChangePassword = false,
                    CreatedAt = DateTime.UtcNow
                };

                await userRepo.CreateAsync(newUser, ct);
                await userRepo.SetInvitationTokenAsync(newUser.Id, tokenHash, DateTime.UtcNow.AddDays(3), ct);

                await orgRepo.AddMemberAsync(new OrganisationMembership
                {
                    UserId = newUser.Id,
                    OrganisationId = id,
                    IsOwner = isFirstMember,
                    JoinedAt = DateTime.UtcNow,
                    InvitedByUserId = currentUser.UserId
                }, ct);

                auditLogger.UserInvited(id, body.Email, currentUser.UserId, isNewUser: true);
                var inviterForNew = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress, platformSettings.EmailSenderDisplayName,
                    org, newUser, baseUrl,
                    inviterName: inviterForNew?.DisplayName ?? "An administrator",
                    isNewUser: true, isSSoOnly: false, invitationUrl: invitationUrl, auditLogger: auditLogger);
                if (isFirstMember)
                {
                    var (ownerFirst, ownerLast) = SplitDisplayName(newUser.DisplayName);
                    _ = beaconWebhook.SendOwnerAssignedAsync(id, ownerFirst, ownerLast, newUser.Email, CancellationToken.None);
                }
                else
                {
                    var (addedFirst, addedLast) = SplitDisplayName(newUser.DisplayName);
                    _ = beaconWebhook.SendUserAddedAsync(id, newUser.Email, addedFirst, addedLast, CancellationToken.None);
                }

                return Results.Created($"/api/organisations/{id}/members/{newUser.Id}", newUser.ToResponse());
            }
            else
            {
                var newUser = new User
                {
                    Id = Guid.NewGuid(),
                    Email = body.Email.ToLowerInvariant(),
                    DisplayName = body.DisplayName!,
                    PasswordHash = null,
                    MustChangePassword = false,
                    CreatedAt = DateTime.UtcNow
                };

                await userRepo.CreateAsync(newUser, ct);

                await orgRepo.AddMemberAsync(new OrganisationMembership
                {
                    UserId = newUser.Id,
                    OrganisationId = id,
                    IsOwner = isFirstMember,
                    JoinedAt = DateTime.UtcNow,
                    InvitedByUserId = currentUser.UserId
                }, ct);

                auditLogger.UserInvited(id, body.Email, currentUser.UserId, isNewUser: true);
                var inviterForNew = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress, platformSettings.EmailSenderDisplayName,
                    org, newUser, baseUrl,
                    inviterName: inviterForNew?.DisplayName ?? "An administrator",
                    isNewUser: true, isSSoOnly: true, invitationUrl: null, auditLogger: auditLogger);
                if (isFirstMember)
                {
                    var (ownerFirst, ownerLast) = SplitDisplayName(newUser.DisplayName);
                    _ = beaconWebhook.SendOwnerAssignedAsync(id, ownerFirst, ownerLast, newUser.Email, CancellationToken.None);
                }
                else
                {
                    var (addedFirst, addedLast) = SplitDisplayName(newUser.DisplayName);
                    _ = beaconWebhook.SendUserAddedAsync(id, newUser.Email, addedFirst, addedLast, CancellationToken.None);
                }

                return Results.Created($"/api/organisations/{id}/members/{newUser.Id}", newUser.ToResponse());
            }
        })
        .WithName("InviteMember")
        .WithSummary("Invite a user to an organisation");

        // POST /api/organisations/{id}/members/{userId}/resend-invitation
        group.MapPost("/{id:guid}/members/{userId:guid}/resend-invitation", async (
            Guid id,
            Guid userId,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IEmailService? emailService,
            IPlatformSettingsRepository platformSettingsRepo,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (!currentUser.IsPlatformAdmin)
            {
                var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (callerMembership is null || !callerMembership.IsOwner)
                    return Results.Forbid();
            }

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            var targetUser = await userRepo.GetByIdAsync(userId, ct);
            if (targetUser is null) return Results.NotFound();

            var targetMembership = await orgRepo.GetMembershipAsync(userId, id, ct);
            if (targetMembership is null)
                return Results.NotFound(new { error = "User is not a member of this organisation." });

            if (targetUser.InvitationTokenHash is null)
                return Results.BadRequest(new { error = "This user has no pending invitation." });

            // Regenerate a fresh 3-day invitation token
            var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            var rawToken = Convert.ToBase64String(tokenBytes)
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
            var tokenHash = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(rawToken)));

            var baseUrl = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";
            var invitationUrl = $"{baseUrl}/accept-invitation?token={Uri.EscapeDataString(rawToken)}";

            await userRepo.SetInvitationTokenAsync(userId, tokenHash, DateTime.UtcNow.AddDays(3), ct);

            var platformSettings = await platformSettingsRepo.GetAsync(ct);
            var inviter = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            _ = TrySendInviteEmailAsync(emailService, platformSettings.EmailSenderAddress, platformSettings.EmailSenderDisplayName,
                org, targetUser, baseUrl,
                inviterName: inviter?.DisplayName ?? "An administrator",
                isNewUser: true, isSSoOnly: false, invitationUrl: invitationUrl, auditLogger: auditLogger);

            auditLogger.UserInvited(id, targetUser.Email, currentUser.UserId, isNewUser: false);
            return Results.NoContent();
        })
        .WithName("ResendInvitation")
        .WithSummary("Resend a pending invitation email to an uninvited member");

        // PATCH /api/organisations/{id}/members/{userId}/role
        group.MapPatch("/{id:guid}/members/{userId:guid}/role", async (
            Guid id,
            Guid userId,
            UpdateMemberRoleRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            if (!currentUser.IsPlatformAdmin)
            {
                var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
                if (callerMembership is null || !callerMembership.IsOwner)
                    return Results.Forbid();
            }

            var targetMembership = await orgRepo.GetMembershipAsync(userId, id, ct);
            if (targetMembership is null)
                return Results.NotFound(new { error = "User is not a member of this organisation." });

            // Prevent removing the last owner
            if (targetMembership.IsOwner && !body.IsOwner)
            {
                var members = await orgRepo.GetMembersAsync(id, ct);
                if (!members.Any(m => m.IsOwner && m.UserId != userId))
                    return Results.Conflict(new { error = "Cannot remove owner role from the last owner." });
            }

            await orgRepo.UpdateMemberIsOwnerAsync(userId, id, body.IsOwner, ct);
            auditLogger.UserRoleChanged(id, userId, body.IsOwner, currentUser.UserId);
            if (body.IsOwner)
            {
                var promotedUser = await userRepo.GetByIdAsync(userId, ct);
                if (promotedUser is not null)
                {
                    var (ownerFirst, ownerLast) = SplitDisplayName(promotedUser.DisplayName);
                    _ = beaconWebhook.SendOwnerAssignedAsync(id, ownerFirst, ownerLast, promotedUser.Email, CancellationToken.None);
                }
            }
            return Results.NoContent();
        })
        .WithName("UpdateMemberRole")
        .WithSummary("Promote or demote a member's owner role within an organisation");

        // PATCH /api/organisations/{id}/members/{userId}
        group.MapPatch("/{id:guid}/members/{userId:guid}", async (
            Guid id,
            Guid userId,
            EditMemberRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IPasswordHasher hasher,
            ICurrentUser currentUser,
            IEmailService? emailService,
            IPlatformSettingsRepository platformSettingsRepo,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null || !callerMembership.IsOwner)
                return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            var targetUser = await userRepo.GetByIdAsync(userId, ct);
            if (targetUser is null) return Results.NotFound();

            // Verify the target is actually a member of this org
            var targetMembership = await orgRepo.GetMembershipAsync(userId, id, ct);
            if (targetMembership is null)
                return Results.NotFound(new { error = "User is not a member of this organisation." });

            // Prevent disabling yourself
            if (body.IsDisabled == true && userId == currentUser.UserId)
                return Results.BadRequest(new { error = "You cannot disable your own account." });

            if (!string.IsNullOrWhiteSpace(body.DisplayName))
                await userRepo.UpdateDisplayNameAsync(userId, body.DisplayName.Trim(), ct);

            if (body.IsDisabled.HasValue)
                await userRepo.SetIsDisabledAsync(userId, body.IsDisabled.Value, ct);

            string? temporaryPassword = null;
            if (body.ResetPassword)
            {
                if (targetUser.PasswordHash is null)
                    return Results.BadRequest(new { error = "Password reset is not applicable to SSO-only accounts." });

                temporaryPassword = GenerateTemporaryPassword();
                await userRepo.UpdatePasswordHashAsync(userId, hasher.Hash(temporaryPassword), ct);
                await userRepo.SetMustChangePasswordAsync(userId, true, ct);

                var resetter = await userRepo.GetByIdAsync(currentUser.UserId, ct);
                var resetSettings = await platformSettingsRepo.GetAsync(ct);
                var baseUrlForReset = $"{httpContext.Request.Scheme}://{httpContext.Request.Host}";
                _ = TrySendPasswordResetEmailAsync(emailService, resetSettings.EmailSenderAddress, resetSettings.EmailSenderDisplayName,
                    org, targetUser, baseUrlForReset,
                    inviterName: resetter?.DisplayName ?? "An administrator", temporaryPassword);
            }

            var updated = await userRepo.GetByIdAsync(userId, ct);
            return Results.Ok(new
            {
                user = updated!.ToResponse(),
                temporaryPassword
            });
        })
        .WithName("EditMember")
        .WithSummary("Rename, reset password, or enable/disable a member account");

        // DELETE /api/organisations/{id}/members/{userId}
        group.MapDelete("/{id:guid}/members/{userId:guid}", async (
            Guid id,
            Guid userId,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IReportRepository reportRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null) return Results.Forbid();

            // Only owners can remove other members; anyone can remove themselves
            if (currentUser.UserId != userId && !callerMembership.IsOwner)
                return Results.Forbid();

            // Prevent removing the last owner
            if (callerMembership.IsOwner && userId == currentUser.UserId)
            {
                var members = await orgRepo.GetMembersAsync(id, ct);
                if (!members.Any(m => m.IsOwner && m.UserId != userId))
                    return Results.Conflict(new { error = "Cannot remove the last owner from an organisation." });
            }

            var removedUser = await userRepo.GetByIdAsync(userId, ct);
            await orgRepo.RemoveMemberAsync(userId, id, ct);

            // If the user is no longer a member of any organisation, delete their account.
            var remainingMemberships = await orgRepo.GetMembershipsForUserAsync(userId, ct);
            if (remainingMemberships.Count == 0)
            {
                // Reassign any reports they created to the longest-standing owner of this org.
                var orgMembers = await orgRepo.GetMembersAsync(id, ct);
                var newOwner = orgMembers
                    .Where(m => m.IsOwner)
                    .OrderBy(m => m.User.CreatedAt)
                    .First();

                await reportRepo.ReassignOwnerAsync(userId, newOwner.UserId, ct);
                await userRepo.DeleteAsync(userId, ct);
                if (removedUser is not null)
                    auditLogger.UserDeleted(id, userId, removedUser.Email, currentUser.UserId);
            }

            if (removedUser is not null)
                _ = beaconWebhook.SendUserRemovedAsync(id, removedUser.Email, CancellationToken.None);

            return Results.NoContent();
        })
        .WithName("RemoveMember")
        .WithSummary("Remove a member from an organisation");

        // POST /api/organisations/{id}/tenancies/{tenancyId}/access
        group.MapPost("/{id:guid}/tenancies/{tenancyId:guid}/access", async (
            Guid id,
            Guid tenancyId,
            GrantTenancyAccessRequest body,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null) return Results.Forbid();

            if (!callerMembership.IsOwner)
            {
                // Tenancy Admins may grant access to their own tenancy
                var callerTenancyMembership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
                if (callerTenancyMembership?.Role != Cirrova.Core.Enums.TenancyRole.Admin)
                    return Results.Forbid();
            }

            var tenancy = await tenancyRepo.GetByIdAsync(tenancyId, ct);
            if (tenancy is null || tenancy.OrganisationId != id)
                return Results.NotFound();

            var targetMembership = await orgRepo.GetMembershipAsync(body.UserId, id, ct);
            if (targetMembership is null)
                return Results.BadRequest(new { error = "User is not a member of this organisation." });

            await orgRepo.UpsertTenancyMembershipAsync(new TenancyMembership
            {
                UserId = body.UserId,
                TenancyId = tenancyId,
                Role = body.Role,
                GrantedAt = DateTime.UtcNow,
                GrantedByUserId = currentUser.UserId
            }, ct);

            auditLogger.UserTenancyRoleChanged(id, tenancyId, body.UserId, body.Role.ToString(), currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("GrantTenancyAccess")
        .WithSummary("Grant a user access to a tenancy. Requires org owner or tenancy admin role.");

        // GET /api/organisations/{id}/members/{userId}/tenancy-access
        // Returns all tenancies for the org with the specified user's current role for each.
        group.MapGet("/{id:guid}/members/{userId:guid}/tenancy-access", async (
            Guid id,
            Guid userId,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null || !callerMembership.IsOwner)
                return Results.Forbid();

            var targetMembership = await orgRepo.GetMembershipAsync(userId, id, ct);
            if (targetMembership is null)
                return Results.NotFound(new { error = "User is not a member of this organisation." });

            var tenancies = await orgRepo.GetTenanciesForOrgAsync(id, ct);
            var userAccess = await orgRepo.GetTenancyMembershipsForUserAsync(userId, id, ct);
            var accessMap = userAccess.ToDictionary(m => m.TenancyId);

            return Results.Ok(tenancies.Select(t => new
            {
                tenancyId   = t.Id,
                tenancyName = t.Name,
                role        = accessMap.TryGetValue(t.Id, out var m) ? m.Role.ToString() : (string?)null
            }));
        })
        .WithName("GetUserTenancyAccess")
        .WithSummary("Get a user's tenancy access within an organisation");

        // GET /api/organisations/{id}/sso
        group.MapGet("/{id:guid}/sso", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner) return Results.Forbid();

            var config = await orgRepo.GetSsoConfigAsync(id, ct);
            return Results.Ok(new
            {
                isConfigured = config is not null,
                tenantId     = config?.EntraTenantId,
                updatedAt    = config?.UpdatedAt
            });
        })
        .WithName("GetSsoConfig")
        .WithSummary("Get the Entra ID SSO configuration for an organisation");

        // PUT /api/organisations/{id}/sso
        group.MapPut("/{id:guid}/sso", async (
            Guid id,
            UpdateSsoConfigRequest body,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner) return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            if (!OrgLicenceEntitlements.For(org).SsoAccess)
                return Results.Problem("Entra ID SSO is not available on your current plan. Please upgrade to Control or above.", statusCode: 403);

            if (string.IsNullOrWhiteSpace(body.TenantId))
                return Results.BadRequest(new { error = "TenantId is required." });

            await orgRepo.UpsertSsoConfigAsync(new OrganisationSsoConfig
            {
                OrganisationId = id,
                EntraTenantId  = body.TenantId.Trim(),
                UpdatedAt      = DateTime.UtcNow
            }, ct);

            auditLogger.OrganisationSsoConfigChanged(id, "Upserted", currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("UpdateSsoConfig")
        .WithSummary("Save or replace the Entra ID SSO configuration for an organisation");

        // DELETE /api/organisations/{id}/sso
        group.MapDelete("/{id:guid}/sso", async (
            Guid id,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner) return Results.Forbid();

            await orgRepo.DeleteSsoConfigAsync(id, ct);
            auditLogger.OrganisationSsoConfigChanged(id, "Deleted", currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("DeleteSsoConfig")
        .WithSummary("Remove Entra ID SSO configuration from an organisation");

        // DELETE /api/organisations/{id}/tenancies/{tenancyId}/access/{userId}
        group.MapDelete("/{id:guid}/tenancies/{tenancyId:guid}/access/{userId:guid}", async (
            Guid id,
            Guid tenancyId,
            Guid userId,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var callerMembership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (callerMembership is null) return Results.Forbid();

            // Mirrors the grant endpoint: the tenancy must belong to the organisation in the
            // path, otherwise an owner of one org could revoke access within another.
            var tenancy = await tenancyRepo.GetByIdAsync(tenancyId, ct);
            if (tenancy is null || tenancy.OrganisationId != id)
                return Results.NotFound();

            if (!callerMembership.IsOwner)
            {
                // Tenancy Admins may revoke access for their own tenancy
                var callerTenancyMembership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
                if (callerTenancyMembership?.Role != Cirrova.Core.Enums.TenancyRole.Admin)
                    return Results.Forbid();
            }

            await orgRepo.RevokeTenancyMembershipAsync(userId, tenancyId, ct);
            auditLogger.UserTenancyAccessRevoked(id, tenancyId, userId, currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("RevokeTenancyAccess")
        .WithSummary("Revoke a user's access to a tenancy. Requires org owner or tenancy admin role.");

        return app;
    }

    /// <summary>
    /// Generates a cryptographically random temporary password of exactly 16 characters
    /// containing uppercase, lowercase, digits, and symbols.
    /// </summary>
    private static string GenerateTemporaryPassword()
    {
        const string upper   = "ABCDEFGHJKLMNPQRSTUVWXYZ";
        const string lower   = "abcdefghjkmnpqrstuvwxyz";
        const string digits  = "23456789";
        const string symbols = "!@#$%&*";
        const string all     = upper + lower + digits + symbols;

        // Ensure at least one character from each required set
        var required = new[]
        {
            upper[RandomNumberGenerator.GetInt32(upper.Length)],
            lower[RandomNumberGenerator.GetInt32(lower.Length)],
            digits[RandomNumberGenerator.GetInt32(digits.Length)],
            symbols[RandomNumberGenerator.GetInt32(symbols.Length)],
        };

        var rest = Enumerable.Range(0, 12)
            .Select(_ => all[RandomNumberGenerator.GetInt32(all.Length)]);

        // Combine and shuffle
        var chars = required.Concat(rest).ToArray();
        for (int i = chars.Length - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    private static async Task TrySendInviteEmailAsync(
        IEmailService? emailService,
        string? senderAddress,
        string? senderDisplayName,
        Organisation org,
        User invitedUser,
        string baseUrl,
        string inviterName,
        bool isNewUser,
        bool isSSoOnly,
        string? invitationUrl,
        IAuditLogger? auditLogger = null)
    {
        if (emailService is null) return;
        if (string.IsNullOrWhiteSpace(senderAddress)) return;

        try
        {
            var loginUrl = $"{baseUrl}/login";

            string templateName;
            var tokens = new Dictionary<string, string>
            {
                ["user_name"]         = invitedUser.DisplayName,
                ["inviter_name"]      = inviterName,
                ["organisation_name"] = org.Name,
                ["login_url"]         = loginUrl
            };

            if (isNewUser)
            {
                if (isSSoOnly)
                {
                    templateName = "invite-new-user-sso.html";
                }
                else
                {
                    templateName             = "invite-new-user.html";
                    tokens["invitation_url"] = invitationUrl!;
                }
            }
            else
            {
                templateName = "invite-existing-user.html";
            }

            var fromName = string.IsNullOrWhiteSpace(senderDisplayName) ? senderAddress : senderDisplayName;

            var html = EmailTemplateRenderer.Render(templateName, tokens);

            await emailService.SendAsync(
                senderAddress,
                fromName,
                invitedUser.Email,
                invitedUser.DisplayName,
                $"You've been invited to {org.Name} on Cirrova",
                html);

            auditLogger?.InviteEmailSent(org.Id, invitedUser.Email, success: true);
        }
        catch (Exception ex)
        {
            auditLogger?.InviteEmailSent(org.Id, invitedUser.Email, success: false, error: ex.Message);
            // Best-effort: invitation already succeeded, so swallow email errors silently.
        }
    }

    private static (string? first, string? last) SplitDisplayName(string? displayName) =>
        EndpointHelpers.SplitDisplayName(displayName);

    private static async Task TrySendPasswordResetEmailAsync(
        IEmailService? emailService,
        string? senderAddress,
        string? senderDisplayName,
        Organisation org,
        User targetUser,
        string baseUrl,
        string inviterName,
        string plainPassword)
    {
        if (emailService is null) return;
        if (string.IsNullOrWhiteSpace(senderAddress)) return;

        try
        {
            var loginUrl = $"{baseUrl}/login";

            var fromName = string.IsNullOrWhiteSpace(senderDisplayName) ? senderAddress : senderDisplayName;

            var html = EmailTemplateRenderer.Render("password-reset.html", new Dictionary<string, string>
            {
                ["user_name"]         = targetUser.DisplayName,
                ["admin_name"]        = inviterName,
                ["organisation_name"] = org.Name,
                ["email"]             = targetUser.Email,
                ["password"]          = plainPassword,
                ["login_url"]         = loginUrl
            });

            await emailService.SendAsync(
                senderAddress,
                fromName,
                targetUser.Email,
                targetUser.DisplayName,
                $"Your Cirrova password has been reset",
                html);
        }
        catch
        {
            // Best-effort: reset already succeeded, so swallow email errors silently.
        }
    }
}
