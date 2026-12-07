using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class CostAnomalyEndpoints
{
    public static IEndpointRouteBuilder MapCostAnomalyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/anomalies")
            .WithTags("CostAnomalies")
            .RequireAuthorization();

        // GET /api/anomalies
        group.MapGet("/", async (
            ICostAnomalyRepository repo,
            IResourceRepository resourceRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 50,
            AnomalySeverity? severity = null,
            AnomalyStatus? status = null,
            string? subscriptionId = null,
            Guid? tenancyId = null,
            string? sortBy = null,
            bool sortDesc = false,
            string? resourceArmId = null) =>
        {
            take = Math.Clamp(take, 1, 200);
            skip = Math.Max(0, skip);

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Problem("Anomaly data is not available while your subscription is expired.", statusCode: 402);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var filter = new CostAnomalyFilter(severity, status, subscriptionId, tenancyId, allowedTenancyIds, sortBy, sortDesc, resourceArmId);
            var (items, total) = await repo.GetFilteredAsync(filter, skip, take, ct);

            // Resolve ARM resource IDs → stable DB GUIDs so the UI can link to /resources/{id}
            var armIds = items.Select(a => a.ResourceArmId).Distinct();
            var armToGuid = await resourceRepo.GetIdsByArmIdsAsync(armIds, ct);

            var enriched = items.Select(a => new
            {
                a.Id,
                a.ResourceArmId,
                ResourceId = armToGuid.TryGetValue(a.ResourceArmId, out var rid) ? rid : (Guid?)null,
                a.ResourceName,
                a.ResourceType,
                a.ResourceGroup,
                a.SubscriptionId,
                a.SubscriptionName,
                a.Severity,
                a.Status,
                a.BaselineDailyAverage,
                a.AnomalyDailyAverage,
                a.Currency,
                a.Detail,
                a.AnomalyStartDate,
                a.DetectedAt,
                a.AcknowledgedAt,
                a.ResolvedAt,
            });

            return Results.Ok(new
            {
                skip,
                take,
                total,
                items = enriched,
            });
        })
        .WithName("GetCostAnomalies")
        .WithSummary("Get cost anomalies with optional filtering and pagination");

        // GET /api/anomalies/summary
        group.MapGet("/summary", async (
            ICostAnomalyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            string? subscriptionId = null,
            Guid? tenancyId = null) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var filter = new CostAnomalyFilter(SubscriptionId: subscriptionId, TenancyId: tenancyId, AllowedTenancyIds: allowedTenancyIds);
            var summaries = await repo.GetSeveritySummariesAsync(filter, ct);
            return Results.Ok(summaries);
        })
        .WithName("GetCostAnomalySummary")
        .WithSummary("Get per-severity count and estimated monthly cost impact for active anomalies");

        // POST /api/anomalies/{id}/acknowledge
        group.MapPost("/{id:guid}/acknowledge", async (
            Guid id,
            ICostAnomalyRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var ok = await repo.AcknowledgeAsync(id, allowedTenancyIds, ct);
            if (ok) auditLogger.AnomalyAcknowledged(id, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("AcknowledgeCostAnomaly")
        .WithSummary("Acknowledge a cost anomaly");

        return app;
    }
}
