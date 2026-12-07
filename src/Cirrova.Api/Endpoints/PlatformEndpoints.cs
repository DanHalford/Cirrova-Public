using Azure.Core;
using Azure.Security.KeyVault.Secrets;
using Azure.Storage.Blobs;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Beacon;
using Cirrova.Infrastructure.Adx;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Demo;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Reporting;
using Kusto.Data.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Azure.Identity;

namespace Cirrova.Api.Endpoints;

public static class PlatformEndpoints
{
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/platform")
            .WithTags("Admin")
            .RequireAuthorization("PlatformAdmin");

        // GET /api/admin/platform/stats
        // Returns platform-level statistics: total organisation and tenancy counts.
        group.MapGet("/stats", async (
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            CancellationToken ct) =>
        {
            var orgs     = await orgRepo.GetAllAsync(ct);
            var tenancies = await tenancyRepo.GetAllAsync(cancellationToken: ct);
            return Results.Ok(new
            {
                orgCount     = orgs.Count,
                tenancyCount = tenancies.Count,
            });
        })
        .WithName("GetPlatformStats")
        .WithSummary("Platform admin: get platform-level statistics");

        // GET /api/admin/platform/organisations
        // Returns all organisations with their snapshot schedule and SaaS licence configuration.
        group.MapGet("/organisations", async (
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var orgs = await orgRepo.GetAllAsync(ct);
            return Results.Ok(orgs.Select(o => new
            {
                o.Id,
                o.Name,
                o.Slug,
                o.CreatedAt,
                o.IsDemo,
                o.ScheduleIntervalHours,
                o.ScheduleOffsetMinutes,
                licenceLevel         = o.SaasLicenceLevel.ToString(),
                o.SaasIsTrial,
                o.SaasTrialStartedAt,
                o.SaasMaxResources,
                o.SaasMaxTenancies,
                o.SaasLicenceExpiresAt,
            }));
        })
        .WithName("GetPlatformOrganisations")
        .WithSummary("Platform admin: list organisations with schedule and SaaS licence data");

        // GET /api/admin/platform/organisations/{id}
        group.MapGet("/organisations/{id:guid}", async (
            Guid id,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var o = await orgRepo.GetByIdAsync(id, ct);
            if (o is null) return Results.NotFound();

            return Results.Ok(new
            {
                o.Id,
                o.Name,
                o.Slug,
                o.CreatedAt,
                o.IsDemo,
                o.ScheduleIntervalHours,
                o.ScheduleOffsetMinutes,
                licenceLevel         = o.SaasLicenceLevel.ToString(),
                o.SaasIsTrial,
                o.SaasTrialStartedAt,
                o.SaasMaxResources,
                o.SaasMaxTenancies,
                o.SaasLicenceExpiresAt,
            });
        })
        .WithName("GetPlatformOrganisation")
        .WithSummary("Platform admin: get a single organisation with schedule and SaaS licence data");

        // PATCH /api/admin/platform/organisations/{id}
        // Renames an organisation. Platform admin only.
        group.MapPatch("/organisations/{id:guid}", async (
            Guid id,
            RenameOrganisationRequest body,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest(new { error = "Organisation name is required." });

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            var oldName = org.Name;
            org.Name = body.Name.Trim();
            await orgRepo.UpdateAsync(org, ct);

            auditLogger.OrganisationRenamed(id, oldName, org.Name, currentUser.UserId);
            return Results.Ok(new { org.Id, org.Name, org.Slug, org.CreatedAt });
        })
        .WithName("RenamePlatformOrganisation")
        .WithSummary("Platform admin: rename an organisation");

        // PATCH /api/admin/platform/organisations/{id}/licence
        // Updates per-organisation SaaS licence settings.
        // LicenceLevel sets the named plan tier; override fields are applied on top of plan defaults.
        // Send null for an override to revert to plan defaults for that field.
        group.MapPatch("/organisations/{id:guid}/licence", async (
            Guid id,
            UpdateOrgLicenceRequest body,
            IOrganisationRepository orgRepo,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            if (body.MaxResources.HasValue && body.MaxResources.Value < 0)
                return Results.BadRequest(new { error = "Max resources must be a positive number." });

            if (body.MaxTenancies.HasValue && body.MaxTenancies.Value < 0)
                return Results.BadRequest(new { error = "Max tenancies must be a positive number." });

            var previousLicenceLevel = org.SaasLicenceLevel;

            if (body.LicenceLevel.HasValue)
            {
                org.SaasLicenceLevel = body.LicenceLevel.Value;
                // Upgrading from a trial to a named plan clears the trial flag
                if (body.LicenceLevel.Value != SaasLicenceLevel.Trial)
                    org.SaasIsTrial = false;
            }

            if (body.MaxResources is not null) org.SaasMaxResources = body.MaxResources;
            if (body.MaxTenancies is not null) org.SaasMaxTenancies = body.MaxTenancies;
            if (body.LicenceExpiresAt is not null) org.SaasLicenceExpiresAt = body.LicenceExpiresAt;
            if (body.ClearLicenceExpiry == true) org.SaasLicenceExpiresAt = null;

            await orgRepo.UpdateAsync(org, ct);

            if (body.LicenceLevel.HasValue && org.SaasLicenceLevel != previousLicenceLevel)
                _ = beaconWebhook.SendSubscriptionChangedAsync(org.Id, org.SaasLicenceLevel.ToString().ToLowerInvariant(), CancellationToken.None);

            if (body.LicenceExpiresAt.HasValue
                && body.LicenceExpiresAt.Value > DateTime.UtcNow
                && org.SaasLicenceLevel is not SaasLicenceLevel.None and not SaasLicenceLevel.Trial)
                _ = beaconWebhook.SendBillingSucceededAsync(org.Id, CancellationToken.None);

            return Results.Ok(new
            {
                org.Id,
                licenceLevel         = org.SaasLicenceLevel.ToString(),
                org.SaasIsTrial,
                org.SaasMaxResources,
                org.SaasMaxTenancies,
                org.SaasLicenceExpiresAt,
            });
        })
        .WithName("UpdateOrgLicence")
        .WithSummary("Platform admin: update per-organisation SaaS licence settings");

        // DELETE /api/admin/platform/organisations/{id}
        // Deletes an organisation and all its data (tenancies, resources, runs, members).
        // All members are removed; user accounts with no remaining org memberships are deleted.
        group.MapDelete("/organisations/{id:guid}", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            ISnapshotRunRepository runRepo,
            IUserRepository userRepo,
            IReportRepository reportRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            // Delete each tenancy and all its associated data (resources, costs, anomalies, runs).
            var tenancies = await orgRepo.GetTenanciesForOrgAsync(id, ct);
            foreach (var tenancy in tenancies)
                await tenancyRepo.DeleteAsync(tenancy.Id, ct);

            // Purge any snapshot runs still referencing this org (e.g. cross-tenancy runs detached by tenancy deletion).
            await runRepo.DeleteAllForOrganisationAsync(id, ct);

            // Remove each member; delete user accounts that have no other org memberships.
            var members = await orgRepo.GetMembersAsync(id, ct);
            foreach (var membership in members)
            {
                await orgRepo.RemoveMemberAsync(membership.UserId, id, ct);

                var remaining = await orgRepo.GetMembershipsForUserAsync(membership.UserId, ct);
                if (remaining.Count == 0)
                {
                    var owners = members.Where(m => m.IsOwner).ToList();
                    var fallbackOwner = owners.Count > 0 ? owners[0] : null;
                    if (fallbackOwner is not null && fallbackOwner.UserId != membership.UserId)
                        await reportRepo.ReassignOwnerAsync(membership.UserId, fallbackOwner.UserId, ct);

                    var user = await userRepo.GetByIdAsync(membership.UserId, ct);
                    await userRepo.DeleteAsync(membership.UserId, ct);
                    if (user is not null)
                        auditLogger.UserDeleted(id, membership.UserId, user.Email, currentUser.UserId);
                }
            }

            var orgName = org.Name;
            await orgRepo.DeleteAsync(id, ct);

            auditLogger.OrganisationDeleted(id, orgName, currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("DeletePlatformOrganisation")
        .WithSummary("Platform admin: delete an organisation and all its data");

        // POST /api/admin/platform/organisations/{id}/beacon-import
        // Sends the organisation's current data to the Beacon bulk-import webhook.
        group.MapPost("/organisations/{id:guid}/beacon-import", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ISnapshotRunRepository runRepo,
            IBeaconWebhookService beaconWebhook,
            BeaconOptions beaconOptions,
            CancellationToken ct) =>
        {
            if (!beaconOptions.IsConfigured)
                return Results.Problem(detail: "Beacon is not configured.", statusCode: 503);

            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();

            var members  = await orgRepo.GetMembersAsync(id, ct);
            var tenancies = await orgRepo.GetTenanciesForOrgAsync(id, ct);
            var recentRuns = await runRepo.GetRecentAsync(id, 1, ct);
            var completedCount = await runRepo.CountCompletedForOrganisationAsync(id, ct);

            var status = org.SaasLicenceLevel switch
            {
                SaasLicenceLevel.None  => "Lead",
                SaasLicenceLevel.Trial => org.SaasIsTrial ? "TrialActive" : "TrialExpired",
                _                      => "ActiveCustomer"
            };

            var plan = org.SaasLicenceLevel == SaasLicenceLevel.None
                ? null
                : org.SaasLicenceLevel.ToString();

            var billingStatus = org.SaasLicenceLevel switch
            {
                SaasLicenceLevel.None or SaasLicenceLevel.Trial => null,
                _ => org.SaasLicenceExpiresAt.HasValue && org.SaasLicenceExpiresAt.Value < DateTime.UtcNow
                    ? "cancelled"
                    : "active"
            };

            var primaryTenancy = tenancies.FirstOrDefault(t => t.IsEnabled) ?? tenancies.FirstOrDefault();

            var logonDates = members
                .Where(m => m.User?.LastLoginAt.HasValue == true)
                .Select(m => m.User!.LastLoginAt!.Value)
                .ToList();
            DateTime? lastAdminLogon = logonDates.Count > 0 ? logonDates.Max() : null;

            var lastRun = recentRuns.FirstOrDefault();
            DateTime? lastIngestionAt = lastRun?.CompletedAt;
            string? lastIngestionStatus = lastRun is null ? null : lastRun.Status switch
            {
                RunStatus.Completed => "completed",
                RunStatus.Failed    => "failed",
                var s               => s.ToString().ToLowerInvariant()
            };

            var ownerMembership = members.FirstOrDefault(m => m.IsOwner);
            BeaconImportContact? owner = null;
            if (ownerMembership?.User is { } ownerUser)
            {
                var (first, last) = EndpointHelpers.SplitDisplayName(ownerUser.DisplayName);
                owner = new BeaconImportContact(ownerUser.Email, first, last);
            }

            var users = members
                .Where(m => !m.IsOwner && m.User is not null)
                .Select(m =>
                {
                    var (first, last) = EndpointHelpers.SplitDisplayName(m.User!.DisplayName);
                    return new BeaconImportContact(m.User.Email, first, last);
                })
                .ToList();

            await beaconWebhook.SendOrganisationImportAsync(
                org.Id, org.Name,
                status, plan, billingStatus,
                azureTenantConnected: tenancies.Count > 0,
                primaryTenancy?.AzureTenantId,
                primaryTenancy?.Name,
                lastAdminLogon,
                lastIngestionAt, lastIngestionStatus,
                lastIngestionCompleted: completedCount > 0,
                owner, users, ct);

            return Results.Ok(new { sent = true });
        })
        .WithName("SendOrganisationToBeacon")
        .WithSummary("Platform admin: send a single organisation's data to Beacon import webhook");

        // POST /api/admin/platform/organisations/{id}/demo/seed
        // Populates a demo organisation with 6 months of synthetic resources, costs, metrics,
        // and weekly historical snapshot runs. Safe to re-run: all data upserts are idempotent.
        group.MapPost("/organisations/{id:guid}/demo/seed", async (
            Guid id,
            IOrganisationRepository orgRepo,
            DemoBackfillService backfillService,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(id, ct);
            if (org is null) return Results.NotFound();
            if (!org.IsDemo)
                return Results.BadRequest(new { error = "This organisation is not marked as a demo organisation." });

            await backfillService.SeedAsync(id, ct);
            return Results.Ok(new { seeded = true });
        })
        .WithName("SeedDemoOrganisation")
        .WithSummary("Platform admin: seed a demo organisation with 6 months of synthetic data");

        // GET /api/admin/platform/runs
        // Returns a paginated, optionally filtered and sorted list of snapshot runs across all organisations.
        group.MapGet("/runs", async (
            ISnapshotRunRepository runRepository,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 50,
            string? search = null,
            string sort = "startedAt",
            bool asc = false) =>
        {
            skip = Math.Max(0, skip);
            take = Math.Clamp(take, 1, 200);

            // Load all organisations once (small set); used for name resolution and org-name search.
            var orgs    = await orgRepo.GetAllAsync(ct);
            var orgMap  = orgs.ToDictionary(o => o.Id, o => o.Name);

            // Pre-resolve org IDs whose name matches the search term so the repo can OR-filter them.
            Guid[]? orgIdFilter = null;
            if (!string.IsNullOrWhiteSpace(search))
            {
                orgIdFilter = orgs
                    .Where(o => o.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                    .Select(o => o.Id)
                    .ToArray();
            }

            var (items, total) = await runRepository.GetAllPagedAsync(
                skip, take, search, orgIdFilter, sort, asc, ct);

            // Apply in-memory sorts for columns not on the runs table or not easily SQL-translated.
            IEnumerable<Core.Models.SnapshotRun> ordered = items;
            if (sort == "organisationName")
            {
                ordered = asc
                    ? items.OrderBy(r => r.OrganisationId.HasValue && orgMap.TryGetValue(r.OrganisationId.Value, out var n) ? n : "")
                    : items.OrderByDescending(r => r.OrganisationId.HasValue && orgMap.TryGetValue(r.OrganisationId.Value, out var n) ? n : "");
            }
            else if (sort == "duration")
            {
                static double DurationSeconds(Core.Models.SnapshotRun r) =>
                    (r.CompletedAt ?? DateTime.UtcNow).Subtract(r.StartedAt).TotalSeconds;

                ordered = asc
                    ? items.OrderBy(DurationSeconds)
                    : items.OrderByDescending(DurationSeconds);
            }

            var projected = ordered.Select(r => new
            {
                r.Id,
                r.StartedAt,
                r.CompletedAt,
                Status           = r.Status.ToString(),
                TriggerSource    = r.TriggerSource.ToString(),
                RunType          = r.RunType.ToString(),
                r.ResourcesCollected,
                r.CostRowsCollected,
                r.UtilisationRowsCollected,
                r.ErrorMessage,
                OrganisationId   = r.OrganisationId,
                OrganisationName = r.OrganisationId.HasValue && orgMap.TryGetValue(r.OrganisationId.Value, out var orgName) ? orgName : null,
                TenancyId        = r.TenancyId,
                TenancyName      = r.Tenancy?.Name,
                Subscriptions    = r.Subscriptions.Select(s => new
                {
                    s.SubscriptionId,
                    s.SubscriptionName,
                    s.ResourcesCollected,
                    s.CostRowsCollected,
                    s.UtilisationRowsCollected,
                    s.CompletedAt,
                    s.ErrorMessage,
                }).ToList(),
            }).ToList();

            return Results.Ok(new { skip, take, total, items = projected });
        })
        .WithName("GetPlatformRuns")
        .WithSummary("Platform admin: list paginated snapshot runs across all organisations");

        // POST /api/admin/platform/schedules/rebalance
        // Redistributes snapshot schedule offsets evenly across each interval group,
        // based purely on organisation count within that group.
        group.MapPost("/schedules/rebalance", async (
            IOrganisationRepository orgRepo,
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var granularityMins = int.TryParse(
                configuration["Cirrova:SnapshotSchedule:SlotGranularityMinutes"], out var gm) ? gm : 1;

            var orgs = await orgRepo.GetAllAsync(ct);
            if (orgs.Count == 0)
                return Results.Ok(Array.Empty<object>());

            // Group by interval, then assign evenly-spaced offsets within each group.
            var groups = orgs
                .GroupBy(o => o.ScheduleIntervalHours > 0 ? o.ScheduleIntervalHours : 6)
                .ToList();

            var results = new List<object>();

            foreach (var grp in groups)
            {
                var intervalMinutes = grp.Key * 60;
                var members = grp.OrderBy(o => o.Id).ToList();
                var count = members.Count;

                for (var i = 0; i < count; i++)
                {
                    var rawOffset = (int)Math.Round((double)i * intervalMinutes / count);
                    // Round to the nearest slot granularity
                    var offset = (rawOffset / Math.Max(1, granularityMins)) * Math.Max(1, granularityMins);

                    var org = members[i];
                    org.ScheduleOffsetMinutes = offset;
                    await orgRepo.UpdateAsync(org, ct);

                    results.Add(new
                    {
                        org.Id,
                        org.Name,
                        org.ScheduleIntervalHours,
                        org.ScheduleOffsetMinutes,
                    });
                }
            }

            return Results.Ok(results);
        })
        .WithName("RebalanceSnapshotSchedules")
        .WithSummary("Platform admin: rebalance snapshot schedule offsets across organisations");

        // GET /api/admin/platform/email
        // Returns the platform-level email sender configuration.
        group.MapGet("/email", async (
            IPlatformSettingsRepository platformSettingsRepo,
            [Microsoft.AspNetCore.Mvc.FromServices] EmailOptions? emailOptions,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);
            return Results.Ok(new
            {
                settings.EmailSenderAddress,
                settings.EmailSenderDisplayName,
                IsEmailServiceConfigured = emailOptions is not null,
            });
        })
        .WithName("GetPlatformEmailSettings")
        .WithSummary("Platform admin: get platform-level email sender settings");

        // PATCH /api/admin/platform/email
        // Updates the platform-level email sender settings.
        group.MapPatch("/email", async (
            PlatformEmailSettingsRequest body,
            IPlatformSettingsRepository platformSettingsRepo,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);

            if (body.EmailSenderAddress is not null)
                settings.EmailSenderAddress = string.IsNullOrWhiteSpace(body.EmailSenderAddress)
                    ? null
                    : body.EmailSenderAddress.Trim();

            if (body.EmailSenderDisplayName is not null)
                settings.EmailSenderDisplayName = string.IsNullOrWhiteSpace(body.EmailSenderDisplayName)
                    ? null
                    : body.EmailSenderDisplayName.Trim();

            await platformSettingsRepo.UpsertAsync(settings, ct);

            return Results.Ok(new
            {
                settings.EmailSenderAddress,
                settings.EmailSenderDisplayName,
            });
        })
        .WithName("UpdatePlatformEmailSettings")
        .WithSummary("Platform admin: update platform-level email sender settings");

        // POST /api/admin/platform/email/test
        // Sends a test email to the requesting platform admin.
        group.MapPost("/email/test", async (
            IPlatformSettingsRepository platformSettingsRepo,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IEmailService? emailService,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);

            if (string.IsNullOrWhiteSpace(settings.EmailSenderAddress))
                return Results.BadRequest(new { error = "No sender address has been configured." });

            if (emailService is null)
                return Results.Problem(
                    detail: "The email service is not configured. Ensure Cirrova:Email settings are populated.",
                    statusCode: 503);

            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            var fromName = string.IsNullOrWhiteSpace(settings.EmailSenderDisplayName)
                ? settings.EmailSenderAddress
                : settings.EmailSenderDisplayName;

            var html = EmailTemplateRenderer.Render("test.html", new Dictionary<string, string>
            {
                ["organisation_name"] = "the platform",
                ["sender_address"]    = settings.EmailSenderAddress
            });

            await emailService.SendAsync(
                settings.EmailSenderAddress,
                fromName,
                user.Email,
                user.DisplayName,
                "Cirrova platform email test",
                html,
                cancellationToken: ct);

            return Results.NoContent();
        })
        .WithName("SendPlatformTestEmail")
        .WithSummary("Platform admin: send a test email to verify platform email settings");

        // GET /api/admin/platform/logs
        // Returns log entries across all organisations. Supports filtering by org, level, event type,
        // search text, and a platform-only flag (logs with no associated organisation).
        group.MapGet("/logs", async (
            ICslQueryProvider queryClient,
            AdxOptions adxOptions,
            DateTime? from,
            DateTime? to,
            string? level,
            string? eventType,
            string? search,
            Guid? orgId,
            CancellationToken ct,
            bool platformOnly = false,
            int take = 100
            ) =>
        {
            take = Math.Clamp(take, 1, 500);

            var fromUtc = (from ?? DateTime.UtcNow.AddDays(-1)).ToUniversalTime();
            var toUtc   = (to   ?? DateTime.UtcNow).ToUniversalTime();

            const string kql = """
                declare query_parameters(
                    p_org_id:string,
                    p_from:datetime,
                    p_to:datetime,
                    p_level:string,
                    p_event_type:string,
                    p_search:string,
                    p_platform_only:bool,
                    p_take:long
                );
                ApplicationLogs
                | where Timestamp between (p_from .. p_to)
                | where isempty(p_org_id)    or OrganisationId == p_org_id
                | where not(p_platform_only) or isempty(OrganisationId)
                | where isempty(p_level)      or Level     == p_level
                | where isempty(p_event_type) or EventType == p_event_type
                | where isempty(p_search)     or RenderedMessage contains p_search
                | order by Timestamp desc
                | take p_take
                | project Timestamp, Level, EventType, RenderedMessage, OrganisationId, UserId, Exception, IpAddress, UserAgent, Properties = tostring(Properties)
                """;

            var crp = new ClientRequestProperties();
            crp.SetParameter("p_org_id",       orgId.HasValue ? orgId.Value.ToString() : "");
            crp.SetParameter("p_from",         fromUtc);
            crp.SetParameter("p_to",           toUtc);
            crp.SetParameter("p_level",        level      ?? "");
            crp.SetParameter("p_event_type",   eventType  ?? "");
            crp.SetParameter("p_search",       search     ?? "");
            crp.SetParameter("p_platform_only", platformOnly);
            crp.SetParameter("p_take",         (long)take);

            try
            {
                using var reader = await queryClient.ExecuteQueryAsync(adxOptions.Database, kql, crp, ct);
                var rows = new List<object>();
                while (reader.Read())
                {
                    rows.Add(new
                    {
                        timestamp       = reader.GetDateTime(0),
                        level           = reader.IsDBNull(1) ? null : reader.GetString(1),
                        eventType       = reader.IsDBNull(2) ? null : reader.GetString(2),
                        renderedMessage = reader.IsDBNull(3) ? null : reader.GetString(3),
                        organisationId  = reader.IsDBNull(4) ? null : reader.GetString(4),
                        userId          = reader.IsDBNull(5) ? null : reader.GetString(5),
                        exception       = reader.IsDBNull(6) ? null : reader.GetString(6),
                        ipAddress       = reader.IsDBNull(7) ? null : reader.GetString(7),
                        userAgent       = reader.IsDBNull(8) ? null : reader.GetString(8),
                        properties      = reader.IsDBNull(9) ? null : reader.GetString(9),
                    });
                }
                return Results.Ok(rows);
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("GetPlatformLogs")
        .WithSummary("Platform admin: query log entries across all organisations");

        // GET /api/admin/platform/infrastructure
        group.MapGet("/infrastructure", async (
            IConfiguration configuration,
            CirrovaDbContext db,
            IResourceMetricDataPointRepository metricRepo,
            CancellationToken ct) =>
        {
            var dbConnStr = configuration.GetConnectionString("CirrovaDb") ?? "";
            string? dbServer = null, dbName = null;
            foreach (var part in dbConnStr.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length != 2) continue;
                var key = kv[0].Trim();
                var val = kv[1].Trim();
                if (key.Equals("Server", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("Data Source", StringComparison.OrdinalIgnoreCase))
                    dbServer = val;
                else if (key.Equals("Database", StringComparison.OrdinalIgnoreCase) ||
                         key.Equals("Initial Catalog", StringComparison.OrdinalIgnoreCase))
                    dbName = val;
            }

            var storageConnStr = configuration["Cirrova:Storage:ConnectionString"] ?? "";
            string? storageAccount = null, storageBlobEndpoint = null;
            var storageParts = storageConnStr
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Split('=', 2))
                .Where(p => p.Length == 2)
                .ToDictionary(p => p[0].Trim(), p => p[1].Trim(), StringComparer.OrdinalIgnoreCase);
            if (storageParts.TryGetValue("AccountName", out var accountName))
            {
                storageAccount = accountName;
                var suffix = storageParts.TryGetValue("EndpointSuffix", out var s) ? s : "core.windows.net";
                storageBlobEndpoint = $"https://{accountName}.blob.{suffix}";
            }

            var costDataPointCount = await db.ResourceDailyCosts.LongCountAsync(ct);
            long? metricDataPointCount;
            try { metricDataPointCount = await metricRepo.CountAsync(ct); }
            catch { metricDataPointCount = null; }

            var buildVersion = System.Reflection.Assembly.GetExecutingAssembly()
                .GetName().Version?.ToString() ?? "unknown";

            return Results.Ok(new
            {
                build = new { version = buildVersion },
                database = new { server = dbServer, database = dbName },
                dbStats  = new { costDataPoints = costDataPointCount, metricDataPoints = metricDataPointCount },
                keyVault = new { uri = configuration["KeyVaultUri"] },
                adx      = new { clusterUri = configuration["Cirrova:Adx:ClusterUri"], database = configuration["Cirrova:Adx:Database"] },
                storage  = new { accountName = storageAccount, blobEndpoint = storageBlobEndpoint, containerName = configuration["Cirrova:Storage:ContainerName"] },
                identity = new { managedIdentityClientId = configuration["ManagedIdentityClientId"] },
                email    = new { tenantId = configuration["Cirrova:Email:TenantId"], clientId = configuration["Cirrova:Email:ClientId"] },
                collection = new { currencyCode = configuration["Cirrova:Collection:CurrencyCode"], maxConcurrentSubscriptions = configuration["Cirrova:Collection:MaxConcurrentSubscriptions"] }
            });
        })
        .WithName("GetInfrastructure")
        .WithSummary("Platform admin: get non-secret infrastructure connection details");

        // POST /api/admin/platform/infrastructure/test/sql
        group.MapPost("/infrastructure/test/sql", async (
            CirrovaDbContext db,
            CancellationToken ct) =>
        {
            try
            {
                var ok = await db.Database.CanConnectAsync(ct);
                return ok
                    ? Results.NoContent()
                    : Results.Problem(detail: "CanConnectAsync returned false.", statusCode: 503);
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestSqlConnection")
        .WithSummary("Platform admin: test connectivity to the SQL database");

        // POST /api/admin/platform/infrastructure/test/adx
        group.MapPost("/infrastructure/test/adx", async (
            ICslQueryProvider queryClient,
            AdxOptions adxOptions,
            CancellationToken ct) =>
        {
            try
            {
                using var reader = await queryClient.ExecuteQueryAsync(
                    adxOptions.Database, "print now()", new ClientRequestProperties());
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestAdxConnection")
        .WithSummary("Platform admin: test connectivity to Azure Data Explorer");

        // POST /api/admin/platform/infrastructure/test/storage
        group.MapPost("/infrastructure/test/storage", async (
            [FromServices] StorageOptions? storageOptions,
            CancellationToken ct) =>
        {
            if (storageOptions is null || string.IsNullOrWhiteSpace(storageOptions.ConnectionString))
                return Results.Problem(detail: "Blob Storage is not configured.", statusCode: 503);

            try
            {
                var client = new BlobServiceClient(storageOptions.ConnectionString);
                await client.GetPropertiesAsync(ct);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestStorageConnection")
        .WithSummary("Platform admin: test connectivity to Azure Blob Storage");

        // POST /api/admin/platform/infrastructure/test/keyvault
        group.MapPost("/infrastructure/test/keyvault", async (
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var kvUri = configuration["KeyVaultUri"];
            if (string.IsNullOrWhiteSpace(kvUri))
                return Results.Problem(detail: "Key Vault URI is not configured.", statusCode: 503);

            try
            {
                var kvCredential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
                {
                    ManagedIdentityClientId = configuration["ManagedIdentityClientId"]
                });
                var client = new SecretClient(new Uri(kvUri), kvCredential);
                await using var enumerator = client.GetPropertiesOfSecretsAsync(ct).GetAsyncEnumerator(ct);
                await enumerator.MoveNextAsync();
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestKeyVaultConnection")
        .WithSummary("Platform admin: test connectivity to Azure Key Vault");

        // POST /api/admin/platform/anomalies/detect
        // Manually triggers anomaly detection for a specific tenancy.
        group.MapPost("/anomalies/detect", async (
            [Microsoft.AspNetCore.Mvc.FromBody] DetectAnomaliesRequest body,
            ICostAnomalyDetector detector,
            CirrovaDbContext db,
            CancellationToken ct) =>
        {
            var subscriptionIds = await db.AzureSubscriptions
                .AsNoTracking()
                .Where(s => s.TenancyId == body.TenancyId)
                .Select(s => s.SubscriptionId)
                .ToListAsync(ct);

            if (subscriptionIds.Count == 0)
                return Results.NotFound(new { error = "No subscriptions found for the specified tenancy." });

            await detector.DetectAsync(subscriptionIds, ct);
            return Results.Ok(new { subscriptionCount = subscriptionIds.Count });
        })
        .WithName("TriggerAnomalyDetection")
        .WithSummary("Platform admin: manually trigger anomaly detection for a tenancy");

        app.MapPlatformApiEndpoints();

        return app;
    }
}

file static class PlatformApiEndpoints
{
    public static IEndpointRouteBuilder MapPlatformApiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/platform")
            .WithTags("Platform")
            .RequireAuthorization("PlatformKey");

        // POST /api/platform/organisations
        // Creates a new organisation and its owner account, then emails the owner a
        // trial-signup link so they can set their password.  Intended for automated
        // sign-up flows called from the public website function app.
        group.MapPost("/organisations", async (
            CreateTrialOrganisationRequest body,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            IAuditLogger auditLogger,
            IPlatformSettingsRepository platformSettingsRepo,
            IEmailService? emailService,
            IBeaconWebhookService beaconWebhook,
            IConfiguration configuration,
            HttpRequest request,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Email))
                return Results.BadRequest(new { error = "Email is required." });

            if (string.IsNullOrWhiteSpace(body.DisplayName))
                return Results.BadRequest(new { error = "DisplayName is required." });

            if (string.IsNullOrWhiteSpace(body.Organisation))
                return Results.BadRequest(new { error = "Organisation is required." });

            if (await userRepo.GetByEmailAsync(body.Email.Trim().ToLowerInvariant(), ct) is not null)
                return Results.Conflict(new { error = "An account with that email address already exists." });

            var slug = System.Text.RegularExpressions.Regex
                .Replace(body.Organisation.ToLowerInvariant().Replace(' ', '-'), @"[^a-z0-9\-]", "")
                .Trim('-');

            var intervalHours   = int.TryParse(configuration["Cirrova:SnapshotSchedule:IntervalHours"],          out var ih) ? ih : 6;
            var granularityMins = int.TryParse(configuration["Cirrova:SnapshotSchedule:SlotGranularityMinutes"], out var gm) ? gm : 1;
            var totalSlots      = (intervalHours * 60) / Math.Max(1, granularityMins);
            var existingCount   = await orgRepo.CountAsync(ct);
            var scheduleOffset  = (existingCount % totalSlots) * granularityMins;

            var trialStartedAt = DateTime.UtcNow;
            var org = await orgRepo.CreateAsync(new Cirrova.Core.Models.Identity.Organisation
            {
                Id                    = Guid.NewGuid(),
                Name                  = body.Organisation.Trim(),
                Slug                  = slug,
                CreatedAt             = trialStartedAt,
                ScheduleIntervalHours = intervalHours,
                ScheduleOffsetMinutes = scheduleOffset,
                SaasLicenceLevel      = SaasLicenceLevel.Trial,
                SaasIsTrial           = true,
                SaasTrialStartedAt    = trialStartedAt,
                SaasLicenceExpiresAt  = trialStartedAt.AddDays(14),
            }, ct);

            var tokenBytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
            var rawToken   = Convert.ToBase64String(tokenBytes)
                .Replace('+', '-').Replace('/', '_').TrimEnd('=');
            var tokenHash  = Convert.ToBase64String(
                System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(rawToken)));

            var user = await userRepo.CreateAsync(new Cirrova.Core.Models.Identity.User
            {
                Id              = Guid.NewGuid(),
                Email           = body.Email.Trim().ToLowerInvariant(),
                DisplayName     = body.DisplayName.Trim(),
                PasswordHash    = null,
                MustChangePassword = false,
                CreatedAt       = DateTime.UtcNow,
            }, ct);

            await userRepo.SetInvitationTokenAsync(user.Id, tokenHash, DateTime.UtcNow.AddDays(3), ct);

            await orgRepo.AddMemberAsync(new Cirrova.Core.Models.Identity.OrganisationMembership
            {
                UserId         = user.Id,
                OrganisationId = org.Id,
                IsOwner        = true,
                JoinedAt       = DateTime.UtcNow,
            }, ct);

            auditLogger.OrganisationCreated(org.Id, org.Name, Guid.Empty);
            auditLogger.UserInvited(org.Id, user.Email, Guid.Empty, isNewUser: true);
            _ = beaconWebhook.SendOrganisationSignedUpAsync(org.Id, org.Name, source: "TrialSignUp", country: null, plan: "Trial", CancellationToken.None);
            _ = beaconWebhook.SendTrialStartedAsync(org.Id, trialStartedAt, org.SaasLicenceExpiresAt, CancellationToken.None);
            var (ownerFirst, ownerLast) = EndpointHelpers.SplitDisplayName(user.DisplayName);
            _ = beaconWebhook.SendOwnerAssignedAsync(org.Id, ownerFirst, ownerLast, user.Email, CancellationToken.None);

            if (emailService is not null)
            {
                var platformSettings = await platformSettingsRepo.GetAsync(ct);
                if (!string.IsNullOrWhiteSpace(platformSettings.EmailSenderAddress))
                {
                    try
                    {
                        var baseUrl      = $"{request.Scheme}://{request.Host}";
                        var invitationUrl = $"{baseUrl}/accept-invitation?token={Uri.EscapeDataString(rawToken)}";

                        var fromName = string.IsNullOrWhiteSpace(platformSettings.EmailSenderDisplayName)
                            ? platformSettings.EmailSenderAddress
                            : platformSettings.EmailSenderDisplayName;

                        var html = EmailTemplateRenderer.Render("trial-signup.html", new Dictionary<string, string>
                        {
                            ["user_name"]        = user.DisplayName,
                            ["organisation_name"] = org.Name,
                            ["invitation_url"]   = invitationUrl,
                        });

                        await emailService.SendAsync(
                            platformSettings.EmailSenderAddress,
                            fromName,
                            user.Email,
                            user.DisplayName,
                            "Welcome to your Cirrova trial",
                            html,
                            cancellationToken: ct);

                        auditLogger.InviteEmailSent(org.Id, user.Email, success: true);
                    }
                    catch (Exception ex)
                    {
                        auditLogger.InviteEmailSent(org.Id, user.Email, success: false, error: ex.Message);
                    }
                }
            }

            return Results.Created($"/api/platform/organisations/{org.Id}", new
            {
                org.Id,
                org.Name,
                org.Slug,
                org.CreatedAt,
                owner = new { user.Id, user.Email, user.DisplayName },
            });
        })
        .WithName("CreateTrialOrganisation")
        .WithSummary("Platform key: create a trial organisation and send the owner a sign-up email");

        return app;
    }
}

/// <summary>Request body for PATCH /api/admin/platform/organisations/{id}.</summary>
file sealed class RenameOrganisationRequest
{
    public string? Name { get; init; }
}

/// <summary>Request body for PATCH /api/admin/platform/organisations/{id}/licence.</summary>
file sealed class UpdateOrgLicenceRequest
{
    /// <summary>Sets the named plan tier. Upgrading away from Trial also clears the trial flag.</summary>
    public SaasLicenceLevel? LicenceLevel     { get; init; }
    /// <summary>Per-org override for max resources. Omit to leave unchanged.</summary>
    public int?               MaxResources     { get; init; }
    /// <summary>Per-org override for max tenancies. Omit to leave unchanged.</summary>
    public int?               MaxTenancies     { get; init; }
    /// <summary>Sets the licence expiry date. Omit to leave unchanged.</summary>
    public DateTime?          LicenceExpiresAt { get; init; }
    /// <summary>When true, removes the expiry date (perpetual licence).</summary>
    public bool?              ClearLicenceExpiry { get; init; }
}

/// <summary>Request body for PATCH /api/admin/platform/email.</summary>
file sealed class PlatformEmailSettingsRequest
{
    public string? EmailSenderAddress { get; init; }
    public string? EmailSenderDisplayName { get; init; }
}

/// <summary>Request body for POST /api/admin/platform/anomalies/detect.</summary>
file sealed class DetectAnomaliesRequest
{
    public Guid TenancyId { get; init; }
}

/// <summary>Request body for POST /api/platform/organisations.</summary>
file sealed class CreateTrialOrganisationRequest
{
    public string? Email { get; init; }
    public string? DisplayName { get; init; }
    public string? Organisation { get; init; }
}
