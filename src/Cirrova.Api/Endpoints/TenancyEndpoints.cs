using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Auth;
using Microsoft.AspNetCore.DataProtection;

namespace Cirrova.Api.Endpoints;

public static class TenancyEndpoints
{
    public static IEndpointRouteBuilder MapTenancyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/tenancies")
            .WithTags("Tenancies")
            .RequireAuthorization();

        // GET /api/tenancies
        group.MapGet("/", async (ITenancyRepository repo, ICurrentUser currentUser, IOrganisationRepository orgRepo, CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var tenancies = await repo.GetAllAsync(allowedTenancyIds, ct);
            return Results.Ok(tenancies.Select(t => t.ToResponse()).ToList());
        })
        .WithName("GetTenancies")
        .WithSummary("List all tenancies");

        // GET /api/tenancies/credential-failures
        group.MapGet("/credential-failures", async (ITenancyRepository repo, ICurrentUser currentUser, CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var failing = await repo.GetInvalidCredentialsByOrgAsync(currentUser.OrganisationId, ct);
            return Results.Ok(failing.Select(t => new { id = t.Id, name = t.Name, error = t.CredentialLastError }).ToList());
        })
        .WithName("GetCredentialFailures")
        .WithSummary("Returns tenancies in the current org with invalid Azure credentials. Requires org owner role.");

        // POST /api/tenancies
        group.MapPost("/", async (
            CreateTenancyRequest body,
            ITenancyRepository repo,
            IOrganisationRepository orgRepo,
            ISnapshotRunRepository runRepo,
            ICollectionQueue queue,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IDataProtectionProvider dataProtectionProvider,
            IBeaconWebhookService beaconWebhook,
            ITenancyCredentialTestService credentialTester,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest("Name is required.");

            if (string.IsNullOrWhiteSpace(body.AzureTenantId))
                return Results.BadRequest("AzureTenantId is required.");

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null)
                return Results.Problem("Organisation not found.", statusCode: 500);

            var entitlements = OrgLicenceEntitlements.For(org);
            if (entitlements.MaxTenancies == 0)
                return Results.Problem("Your current plan does not permit Azure tenancies. Please upgrade to add a tenancy.", statusCode: 403);

            if (entitlements.MaxTenancies is not null)
            {
                var existing = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
                if (existing.Count >= entitlements.MaxTenancies)
                    return Results.Problem(
                        $"Your plan allows a maximum of {entitlements.MaxTenancies} Azure {(entitlements.MaxTenancies == 1 ? "tenancy" : "tenancies")}. Please upgrade to add more.",
                        statusCode: 403);
            }

            var protector = dataProtectionProvider.CreateProtector(CredentialResolver.ProtectorPurpose);
            var encryptedSecret = body.ClientSecret is not null
                ? protector.Protect(body.ClientSecret)
                : null;

            var credential = new TenancyCredential
            {
                Id = Guid.NewGuid(),
                TenancyId = Guid.Empty, // will be set after tenancy is created
                CredentialType = body.CredentialType,
                ClientId = body.ClientId,
                EncryptedSecret = encryptedSecret,
                CertificateThumbprint = body.CertificateThumbprint,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
                Tenancy = null!
            };

            var tenancy = new AzureTenancy
            {
                Id = Guid.NewGuid(),
                OrganisationId = currentUser.OrganisationId,
                Name = body.Name,
                AzureTenantId = body.AzureTenantId,
                IsEnabled = true,
                CreatedAt = DateTime.UtcNow,
                Credentials = [credential],
                Subscriptions = [],
                SnapshotRuns = []
            };

            var created = await repo.AddAsync(tenancy, ct);

            auditLogger.TenancyCreated(created.Id, created.Name, currentUser.OrganisationId, currentUser.UserId);

            // Test the connection in the background so the endpoint returns quickly.
            // We grab the subscription count from the test and include it in the webhook payload.
            var orgId          = currentUser.OrganisationId;
            var azureTenantId  = tenancy.AzureTenantId;
            var credType       = body.CredentialType;
            var clientId       = body.ClientId;
            var clientSecret   = body.ClientSecret;
            var certThumbprint = body.CertificateThumbprint;
            _ = Task.Run(async () =>
            {
                var testResult = await credentialTester.TestAsync(
                    azureTenantId!, credType, clientId, clientSecret, certThumbprint);
                int? subscriptionCount = testResult.Success ? testResult.SubscriptionCount : null;
                await beaconWebhook.SendAzureTenantConnectedAsync(orgId, azureTenantId, subscriptionCount, CancellationToken.None);
            });

            if (OrgLicenceEntitlements.GetEnforcementLevel(org) == LicenceEnforcementLevel.Active)
            {
                // Enqueue three sequential 30-day windows covering the last 90 days.
                // ScheduledAfter ensures the first run doesn't start until the tenancy's
                // Azure subscription discovery has had time to settle (60 s grace period).
                // Subsequent windows are staggered so each starts after the previous one
                // is expected to have finished. They cover different date ranges and can
                // safely overlap, but sequential order avoids resource contention.
                var startAfter = DateTime.UtcNow.AddSeconds(60);
                int[] offsets = [0, 30, 60];

                foreach (var offsetDays in offsets)
                {
                    var run = new SnapshotRun
                    {
                        Id                 = Guid.NewGuid(),
                        OrganisationId     = currentUser.OrganisationId,
                        TenancyId          = created.Id,
                        StartedAt          = DateTime.UtcNow,
                        Status             = RunStatus.Pending,
                        TriggerSource      = TriggerSource.Automatic,
                        RunType            = RunType.DeepHistory,
                        ResourcesCollected = 0,
                        CostRowsCollected  = 0,
                        Subscriptions      = []
                    };
                    await runRepo.CreateAsync(run, ct);
                    await queue.EnqueueAsync(new CollectionRequest
                    {
                        RunId                = run.Id,
                        OrganisationId       = currentUser.OrganisationId,
                        TenancyId            = created.Id,
                        TriggerSource        = TriggerSource.Automatic,
                        RunType              = RunType.DeepHistory,
                        CostWindowOffsetDays = offsetDays,
                        ScheduledAfter       = startAfter,
                    }, ct);
                    auditLogger.SnapshotRunTriggered(run.Id, "Automatic (tenancy created)", created.Name, currentUser.OrganisationId);
                }
            }

            return Results.CreatedAtRoute(
                "GetTenancyById",
                new { id = created.Id },
                created.ToResponse());
        })
        .WithName("CreateTenancy")
        .WithSummary("Create a new tenancy");

        // GET /api/tenancies/{id}/members
        group.MapGet("/{id:guid}/members", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            // A tenancy is only ever visible to its own organisation.
            if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, id, ct))
                return Results.NotFound();

            if (!currentUser.IsOrgOwner)
            {
                var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, id, ct);
                if (membership is null || membership.Role != Cirrova.Core.Enums.TenancyRole.Admin)
                    return Results.Forbid();
            }

            var members = await orgRepo.GetTenancyMembersAsync(id, ct);
            return Results.Ok(members.Select(m => new
            {
                userId      = m.UserId,
                email       = m.User.Email,
                displayName = m.User.DisplayName,
                role        = m.Role.ToString(),
                grantedAt   = m.GrantedAt
            }));
        })
        .WithName("GetTenancyMembers")
        .WithSummary("List all users with access to a tenancy");

        // GET /api/tenancies/{id}
        group.MapGet("/{id:guid}", async (Guid id, ITenancyRepository repo, ICurrentUser currentUser, IOrganisationRepository orgRepo, CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
            {
                var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, id, ct);
                if (membership is null) return Results.NotFound();
            }

            var tenancy = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            return tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId
                ? Results.NotFound()
                : Results.Ok(tenancy.ToResponse());
        })
        .WithName("GetTenancyById")
        .WithSummary("Get a tenancy by ID");

        // PUT /api/tenancies/{id}
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateTenancyRequest body,
            ITenancyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            IDataProtectionProvider dataProtectionProvider,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
            {
                var callerTenancyMembership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, id, ct);
                if (callerTenancyMembership?.Role != Cirrova.Core.Enums.TenancyRole.Admin)
                    return Results.Forbid();

                // Tenancy Admins cannot change credentials, name, or enabled status
                if (body.Name is not null || body.IsEnabled is not null || body.CredentialType.HasValue)
                    return Results.Forbid();
            }

            var existing = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            if (existing is null || existing.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (body.Name is not null) existing.Name = body.Name;
            if (body.IsEnabled is not null) existing.IsEnabled = body.IsEnabled.Value;
            if (body.ClearCostCentreTagPrefix) existing.CostCentreTagPrefix = null;
            else if (body.CostCentreTagPrefix is not null) existing.CostCentreTagPrefix = body.CostCentreTagPrefix;
            if (body.ClearExpiryTagName) existing.ExpiryTagName = null;
            else if (body.ExpiryTagName is not null) existing.ExpiryTagName = body.ExpiryTagName;
            if (body.ClearAnomalyMinDailyIncrease) existing.AnomalyMinDailyIncrease = null;
            else if (body.AnomalyMinDailyIncrease is not null) existing.AnomalyMinDailyIncrease = body.AnomalyMinDailyIncrease;
            if (body.ClearAnomalyMinPercentageIncrease) existing.AnomalyMinPercentageIncrease = null;
            else if (body.AnomalyMinPercentageIncrease is not null) existing.AnomalyMinPercentageIncrease = body.AnomalyMinPercentageIncrease;
            if (body.ClearAnomalyAlertRecipients) existing.AnomalyAlertRecipientsJson = null;
            else if (body.AnomalyAlertRecipients is not null)
                existing.AnomalyAlertRecipientsJson = body.AnomalyAlertRecipients.Count > 0
                    ? System.Text.Json.JsonSerializer.Serialize(body.AnomalyAlertRecipients)
                    : null;

            if (body.ClearTeamsWebhookUrl) existing.TeamsWebhookUrl = null;
            else if (body.TeamsWebhookUrl is not null)
            {
                var tenancyOrg = await orgRepo.GetByIdAsync(existing.OrganisationId, ct);
                if (tenancyOrg is null || !OrgLicenceEntitlements.For(tenancyOrg).TeamsNotifications)
                    return Results.Problem("Teams webhook notifications require a Control or Enterprise licence.", statusCode: 403);
                existing.TeamsWebhookUrl = body.TeamsWebhookUrl;
            }

            if (body.ClearSlackWebhookUrl) existing.SlackWebhookUrl = null;
            else if (body.SlackWebhookUrl is not null)
            {
                var tenancyOrg = await orgRepo.GetByIdAsync(existing.OrganisationId, ct);
                if (tenancyOrg is null || !OrgLicenceEntitlements.For(tenancyOrg).SlackNotifications)
                    return Results.Problem("Slack webhook notifications require a Control or Enterprise licence.", statusCode: 403);
                existing.SlackWebhookUrl = body.SlackWebhookUrl;
            }

            // If replacing credentials, validate first and reset health state in the same save.
            if (body.CredentialType.HasValue)
            {
                if (body.CredentialType.Value == Cirrova.Core.Enums.CredentialType.ServicePrincipalSecret)
                {
                    if (string.IsNullOrWhiteSpace(body.ClientId))
                        return Results.BadRequest("ClientId is required for ServicePrincipalSecret credentials.");
                    if (string.IsNullOrWhiteSpace(body.ClientSecret))
                        return Results.BadRequest("ClientSecret is required for ServicePrincipalSecret credentials.");
                }

                existing.CredentialStatus = CredentialStatus.Unknown;
                existing.CredentialLastChecked = null;
                existing.CredentialLastError = null;
                existing.CredentialFailureNotifiedAt = null;
            }

            await repo.UpdateAsync(existing, ct);

            if (body.CredentialType.HasValue)
            {

                var protector = dataProtectionProvider.CreateProtector(CredentialResolver.ProtectorPurpose);
                var encryptedSecret = body.ClientSecret is not null
                    ? protector.Protect(body.ClientSecret)
                    : null;

                var newCredential = new TenancyCredential
                {
                    Id                    = Guid.NewGuid(),
                    TenancyId             = id,
                    CredentialType        = body.CredentialType.Value,
                    ClientId              = body.ClientId,
                    EncryptedSecret       = encryptedSecret,
                    CertificateThumbprint = body.CertificateThumbprint,
                    IsActive              = true,
                    CreatedAt             = DateTime.UtcNow,
                    Tenancy               = null!
                };

                await repo.ReplaceCredentialAsync(id, newCredential, ct);
            }

            return Results.NoContent();
        })
        .WithName("UpdateTenancy")
        .WithSummary("Update a tenancy");

        // POST /api/tenancies/{id}/test-teams-webhook
        group.MapPost("/{id:guid}/test-teams-webhook", async (
            Guid id,
            TestTeamsWebhookRequest? body,
            ITenancyRepository repo,
            IOrganisationRepository orgRepo,
            ITeamsNotificationService teamsService,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var tenancy = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var webhookUrl = !string.IsNullOrWhiteSpace(body?.WebhookUrl)
                ? body.WebhookUrl
                : tenancy.TeamsWebhookUrl;

            if (string.IsNullOrWhiteSpace(webhookUrl))
                return Results.BadRequest("No Teams webhook URL is configured for this tenancy.");

            var org = await orgRepo.GetByIdAsync(tenancy.OrganisationId, ct);
            if (org is null || !OrgLicenceEntitlements.For(org).TeamsNotifications)
                return Results.Problem("Teams webhook notifications require a Control or Enterprise licence.", statusCode: 403);

            var success = await teamsService.SendTestAsync(webhookUrl, tenancy.Name, ct);
            return success
                ? Results.Ok(new { message = "Test notification sent successfully." })
                : Results.Problem("The Teams webhook returned an error. Check the webhook URL and try again.", statusCode: 502);
        })
        .WithName("TestTeamsWebhook")
        .WithSummary("Send a test notification to the configured Teams webhook. Requires org owner role.");

        // POST /api/tenancies/{id}/test-slack-webhook
        group.MapPost("/{id:guid}/test-slack-webhook", async (
            Guid id,
            TestSlackWebhookRequest? body,
            ITenancyRepository repo,
            IOrganisationRepository orgRepo,
            ISlackNotificationService slackService,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var tenancy = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var webhookUrl = !string.IsNullOrWhiteSpace(body?.WebhookUrl)
                ? body.WebhookUrl
                : tenancy.SlackWebhookUrl;

            if (string.IsNullOrWhiteSpace(webhookUrl))
                return Results.BadRequest("No Slack webhook URL is configured for this tenancy.");

            var org = await orgRepo.GetByIdAsync(tenancy.OrganisationId, ct);
            if (org is null || !OrgLicenceEntitlements.For(org).SlackNotifications)
                return Results.Problem("Slack webhook notifications require a Control or Enterprise licence.", statusCode: 403);

            var success = await slackService.SendTestAsync(webhookUrl, tenancy.Name, ct);
            return success
                ? Results.Ok(new { message = "Test notification sent successfully." })
                : Results.Problem("The Slack webhook returned an error. Check the webhook URL and try again.", statusCode: 502);
        })
        .WithName("TestSlackWebhook")
        .WithSummary("Send a test notification to the configured Slack webhook. Requires org owner role.");

        // POST /api/tenancies/test-credentials
        group.MapPost("/test-credentials", async (
            CreateTenancyRequest body,
            ITenancyCredentialTestService tester,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            if (string.IsNullOrWhiteSpace(body.AzureTenantId))
                return Results.BadRequest("AzureTenantId is required.");

            var result = await tester.TestAsync(
                body.AzureTenantId,
                body.CredentialType,
                body.ClientId,
                body.ClientSecret,
                body.CertificateThumbprint,
                ct);

            return result.Success
                ? Results.Ok(new { subscriptionCount = result.SubscriptionCount })
                : Results.UnprocessableEntity(new { error = result.Error });
        })
        .WithName("TestTenancyCredentials")
        .WithSummary("Test tenancy credentials and subscription visibility. Requires org owner role.");

        // POST /api/tenancies/{id}/trigger-onboarding
        group.MapPost("/{id:guid}/trigger-onboarding", async (
            Guid id,
            ITenancyRepository repo,
            ISnapshotRunRepository runRepo,
            ICollectionQueue queue,
            IAuditLogger auditLogger,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var tenancy = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null)
                return Results.Problem("Organisation not found.", statusCode: 500);

            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Problem(
                    "Data sync is not available while your subscription is expired.",
                    statusCode: 402);

            int[] offsets = [0, 30, 60];
            var runIds = new List<Guid>();

            foreach (var offsetDays in offsets)
            {
                var run = new SnapshotRun
                {
                    Id                 = Guid.NewGuid(),
                    OrganisationId     = currentUser.OrganisationId,
                    TenancyId          = id,
                    StartedAt          = DateTime.UtcNow,
                    Status             = RunStatus.Pending,
                    TriggerSource      = TriggerSource.Manual,
                    RunType            = RunType.DeepHistory,
                    ResourcesCollected = 0,
                    CostRowsCollected  = 0,
                    Subscriptions      = []
                };
                await runRepo.CreateAsync(run, ct);
                await queue.EnqueueAsync(new CollectionRequest
                {
                    RunId                = run.Id,
                    OrganisationId       = currentUser.OrganisationId,
                    TenancyId            = id,
                    TriggerSource        = TriggerSource.Manual,
                    RunType              = RunType.DeepHistory,
                    CostWindowOffsetDays = offsetDays,
                }, ct);
                auditLogger.SnapshotRunTriggered(run.Id, "Manual (onboarding)", tenancy.Name, currentUser.OrganisationId);
                runIds.Add(run.Id);
            }

            return Results.Accepted(value: new { runIds });
        })
        .WithName("TriggerOnboardingRuns")
        .WithSummary("Enqueue the three 30-day deep-history runs that cover the last 90 days. Requires org owner role.");

        // GET /api/tenancies/{id}/summary
        group.MapGet("/{id:guid}/summary", async (Guid id, ITenancyRepository repo, ICurrentUser currentUser, CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            var tenancy = await repo.GetByIdAsync(id, ct);
            // A tenancy is only ever visible to its own organisation.
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var summary = await repo.GetDeletionSummaryAsync(id, ct);
            return Results.Ok(new
            {
                subscriptionCount    = summary.SubscriptionCount,
                resourceCount        = summary.ResourceCount,
                costRowCount         = summary.CostRowCount,
                anomalyCount         = summary.AnomalyCount,
                recommendationCount  = summary.RecommendationCount,
                budgetCount          = summary.BudgetCount,
            });
        })
        .WithName("GetTenancySummary")
        .WithSummary("Get deletion impact summary for a tenancy. Requires org owner role.");

        // DELETE /api/tenancies/{id}
        group.MapDelete("/{id:guid}", async (Guid id, ITenancyRepository repo, IAuditLogger auditLogger, ICurrentUser currentUser, IBeaconWebhookService beaconWebhook, CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Forbid();

            try
            {
                var existing = await repo.GetByIdAsync(id, ct);
                // A tenancy is only ever visible to its own organisation.
                if (existing is null || existing.OrganisationId != currentUser.OrganisationId)
                    return Results.NotFound();

                await repo.DeleteAsync(id, ct);
                auditLogger.TenancyDeleted(existing.Id, existing.Name, currentUser.OrganisationId, currentUser.UserId);
                _ = beaconWebhook.SendAzureTenantDisconnectedAsync(currentUser.OrganisationId, CancellationToken.None);
                return Results.NoContent();
            }
            catch (KeyNotFoundException)
            {
                return Results.NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        })
        .WithName("DeleteTenancy")
        .WithSummary("Delete a tenancy. Requires org owner role.");

        return app;
    }
}
