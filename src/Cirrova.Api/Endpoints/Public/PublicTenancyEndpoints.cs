using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Auth;
using Microsoft.AspNetCore.DataProtection;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicTenancyEndpoints
{
    internal static IEndpointRouteBuilder MapPublicTenancyEndpoints(this IEndpointRouteBuilder v1)
    {
        // -----------------------------------------------------------------------
        // GET /api/public/v1/tenants
        // -----------------------------------------------------------------------
        v1.MapGet("/tenants", async (
            ITenancyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var allowedIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var all = await repo.GetAllAsync(allowedIds, ct);
            var total = all.Count;
            var data = all.Skip((page - 1) * pageSize).Take(pageSize).Select(t => t.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenants")
        .WithSummary("List tenants accessible to the API key holder.");

        // -----------------------------------------------------------------------
        // GET /api/public/v1/tenants/{tenantId}
        // -----------------------------------------------------------------------
        v1.MapGet("/tenants/{tenantId:guid}", async (
            Guid tenantId,
            ITenancyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await repo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            return Results.Ok(tenancy.ToResponse());
        })
        .WithName("PublicGetTenant")
        .WithSummary("Get tenant details.");

        // -----------------------------------------------------------------------
        // POST /api/public/v1/tenants
        // -----------------------------------------------------------------------
        v1.MapPost("/tenants", async (
            CreateTenancyRequest body,
            ITenancyRepository repo,
            IOrganisationRepository orgRepo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IDataProtectionProvider dataProtectionProvider,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner)
                return Results.Json(new { error = "Only org owners may create tenants." }, statusCode: 403);

            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.Json(new { error = "Name is required." }, statusCode: 400);

            if (string.IsNullOrWhiteSpace(body.AzureTenantId))
                return Results.Json(new { error = "AzureTenantId is required." }, statusCode: 400);

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Json(new { error = "Organisation not found." }, statusCode: 500);

            var entitlements = OrgLicenceEntitlements.For(org);
            if (entitlements.MaxTenancies == 0)
                return Results.Json(new { error = "Your current plan does not permit Azure tenants. Please upgrade." }, statusCode: 403);

            if (entitlements.MaxTenancies is not null)
            {
                var existing = await orgRepo.GetTenanciesForOrgAsync(currentUser.OrganisationId, ct);
                if (existing.Count >= entitlements.MaxTenancies)
                    return Results.Json(new { error = $"Your plan allows a maximum of {entitlements.MaxTenancies} Azure tenants." }, statusCode: 403);
            }

            var protector = dataProtectionProvider.CreateProtector(CredentialResolver.ProtectorPurpose);
            var encryptedSecret = body.ClientSecret is not null ? protector.Protect(body.ClientSecret) : null;

            var credential = new TenancyCredential
            {
                Id                    = Guid.NewGuid(),
                TenancyId             = Guid.Empty,
                CredentialType        = body.CredentialType,
                ClientId              = body.ClientId,
                EncryptedSecret       = encryptedSecret,
                CertificateThumbprint = body.CertificateThumbprint,
                IsActive              = true,
                CreatedAt             = DateTime.UtcNow,
                Tenancy               = null!
            };

            var tenancy = new AzureTenancy
            {
                Id             = Guid.NewGuid(),
                OrganisationId = currentUser.OrganisationId,
                Name           = body.Name,
                AzureTenantId  = body.AzureTenantId,
                IsEnabled      = true,
                CreatedAt      = DateTime.UtcNow,
                Credentials    = [credential],
                Subscriptions  = [],
                SnapshotRuns   = []
            };

            var created = await repo.AddAsync(tenancy, ct);
            auditLogger.TenancyCreated(created.Id, created.Name, currentUser.OrganisationId, currentUser.UserId);

            return Results.CreatedAtRoute("PublicGetTenant", new { tenantId = created.Id }, created.ToResponse());
        })
        .WithName("PublicCreateTenant")
        .WithSummary("Create a new tenant. Requires org owner.");

        // -----------------------------------------------------------------------
        // GET /api/public/v1/tenants/{tenantId}/snapshots
        // -----------------------------------------------------------------------
        v1.MapGet("/tenants/{tenantId:guid}/snapshots", async (
            Guid tenantId,
            ISnapshotRunRepository runRepo,
            ITenancyRepository tenancyRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var recentRuns = await runRepo.GetRecentAsync(currentUser.OrganisationId, count: 500, ct);
            var tenantRuns = recentRuns.Where(r => r.TenancyId == tenantId).ToList();
            var total = tenantRuns.Count;
            var data = tenantRuns
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new
                {
                    r.Id,
                    r.TenancyId,
                    status      = r.Status.ToString(),
                    runType     = r.RunType.ToString(),
                    triggeredAt = r.StartedAt,
                    completedAt = r.CompletedAt,
                    r.ResourcesCollected,
                    r.ErrorMessage,
                })
                .ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListTenantSnapshots")
        .WithSummary("List snapshot runs for a tenant.");

        // -----------------------------------------------------------------------
        // POST /api/public/v1/tenants/{tenantId}/snapshots
        // -----------------------------------------------------------------------
        v1.MapPost("/tenants/{tenantId:guid}/snapshots", async (
            Guid tenantId,
            ITenancyRepository tenancyRepo,
            ISnapshotRunRepository runRepo,
            ICollectionQueue queue,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            bool deepHistory = false) =>
        {
            if (!await CanAccessTenancyAsync(currentUser, orgRepo, tenantId, ct))
                return Results.NotFound();

            var tenancy = await tenancyRepo.GetByIdAsync(tenantId, ct);
            if (tenancy is null || tenancy.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Json(new { error = "Organisation not found." }, statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Json(new { error = "Data sync is not available while your subscription is expired." }, statusCode: 402);

            var runType = deepHistory ? RunType.DeepHistory : RunType.Standard;

            var run = new SnapshotRun
            {
                Id                    = Guid.NewGuid(),
                OrganisationId        = currentUser.OrganisationId,
                TenancyId             = tenantId,
                StartedAt             = DateTime.UtcNow,
                Status                = RunStatus.Pending,
                TriggerSource         = TriggerSource.Manual,
                RunType               = runType,
                ResourcesCollected    = 0,
                CostRowsCollected     = 0,
                Subscriptions         = []
            };

            var created = await runRepo.CreateAsync(run, ct);
            await queue.EnqueueAsync(new CollectionRequest
            {
                RunId         = created.Id,
                TenancyId     = tenantId,
                TriggerSource = TriggerSource.Manual,
                RunType       = runType
            }, ct);

            return Results.AcceptedAtRoute(
                "PublicListTenantSnapshots",
                new { tenantId },
                new { runId = created.Id, status = created.Status.ToString() });
        })
        .WithName("PublicTriggerTenantSnapshot")
        .WithSummary("Trigger a snapshot collection run. Returns 202 Accepted. Use ?deepHistory=true for a 30-day historical run.");

        return v1;
    }

    private static async Task<bool> CanAccessTenancyAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenantId,
        CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenantId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenantId, ct);
        return membership is not null;
    }
}
