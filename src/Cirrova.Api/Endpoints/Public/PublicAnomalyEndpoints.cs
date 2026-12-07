using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicAnomalyEndpoints
{
    internal static IEndpointRouteBuilder MapPublicAnomalyEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/anomalies
        v1.MapGet("/anomalies", async (
            ICostAnomalyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            AnomalySeverity? severity = null,
            AnomalyStatus? status = null,
            DateOnly? dateRaised = null,
            Guid? tenancyId = null,
            int page = 1,
            int pageSize = 50) =>
        {
            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);
            var skip = (page - 1) * pageSize;

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            var effectiveTenancyId = tenancyId.HasValue && allowedTenancyIds.Contains(tenancyId.Value)
                ? tenancyId
                : tenancyId.HasValue ? null : (Guid?)null;

            var filter = new CostAnomalyFilter(
                Severity:          severity,
                Status:            status,
                TenancyId:         tenancyId.HasValue && allowedTenancyIds.Contains(tenancyId.Value) ? tenancyId : null,
                AllowedTenancyIds: allowedTenancyIds);

            var (items, total) = await repo.GetFilteredAsync(filter, skip, pageSize, ct);

            var data = items.Select(ProjectAnomaly).ToList();
            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListAnomalies")
        .WithSummary("List anomalies across all accessible tenancies. Filter by severity, status, dateRaised, tenancyId.");

        // GET /api/public/v1/anomalies/{anomalyId}
        v1.MapGet("/anomalies/{anomalyId:guid}", async (
            Guid anomalyId,
            ICostAnomalyRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var filter = new CostAnomalyFilter(AllowedTenancyIds: allowedTenancyIds);

            // Retrieve matching page and find by ID (repository does not expose GetByIdAsync)
            var (items, _) = await repo.GetFilteredAsync(filter, skip: 0, take: 1000, ct);
            var anomaly = items.FirstOrDefault(a => a.Id == anomalyId);

            return anomaly is null ? Results.NotFound() : Results.Ok(ProjectAnomaly(anomaly));
        })
        .WithName("PublicGetAnomaly")
        .WithSummary("Get anomaly by id.");

        // PATCH /api/public/v1/anomalies/{anomalyId}
        v1.MapPatch("/anomalies/{anomalyId:guid}", async (
            Guid anomalyId,
            PatchAnomalyRequest request,
            ICostAnomalyRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

            bool ok;
            switch (request.Status)
            {
                case AnomalyStatus.Acknowledged:
                    ok = await repo.AcknowledgeAsync(anomalyId, allowedTenancyIds, ct);
                    if (ok) auditLogger.AnomalyAcknowledged(anomalyId, currentUser.OrganisationId, currentUser.UserId);
                    break;

                case AnomalyStatus.Resolved:
                    ok = await repo.ResolveAsync(anomalyId, allowedTenancyIds, ct);
                    break;

                default:
                    return Results.Json(new { error = "Supported status values: Acknowledged, Resolved." }, statusCode: 400);
            }

            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("PublicUpdateAnomalyStatus")
        .WithSummary("Update anomaly status. Supported values: Acknowledged, Resolved.");

        return v1;
    }

    private static object ProjectAnomaly(Cirrova.Core.Models.CostAnomaly a) => new
    {
        a.Id,
        a.ResourceArmId,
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
    };

    public record PatchAnomalyRequest(AnomalyStatus Status);
}
