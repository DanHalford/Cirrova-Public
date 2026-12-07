using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Requests;
using Cirrova.Core.Collection;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;
using Microsoft.AspNetCore.Mvc;

namespace Cirrova.Api.Endpoints;

public static class RunEndpoints
{
    public static IEndpointRouteBuilder MapRunEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/runs")
            .WithTags("Runs");

        // POST /api/runs
        group.MapPost("/", async (
            TriggerRunRequest? body,
            ISnapshotRunRepository runRepository,
            ICollectionQueue queue,
            IAuditLogger auditLogger,
            ITenancyRepository tenancyRepository,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null)
                return Results.Problem("Organisation not found.", statusCode: 500);

            if (OrgLicenceEntitlements.GetEnforcementLevel(org) != LicenceEnforcementLevel.Active)
                return Results.Problem(
                    "Data sync is not available while your subscription is expired. Please renew to trigger collection runs.",
                    statusCode: 402);

            var runType = body?.RunType ?? Core.Enums.RunType.Standard;

            var run = new SnapshotRun
            {
                Id = Guid.NewGuid(),
                OrganisationId = currentUser.OrganisationId,
                TenancyId = body?.TenancyId,
                StartedAt = DateTime.UtcNow,
                Status = RunStatus.Pending,
                TriggerSource = TriggerSource.Manual,
                RunType = runType,
                ResourcesCollected = 0,
                CostRowsCollected = 0,
                Subscriptions = []
            };

            var created = await runRepository.CreateAsync(run, ct);

            var request = new CollectionRequest
            {
                RunId = created.Id,
                OrganisationId = currentUser.OrganisationId,
                TenancyId = created.TenancyId,
                TriggerSource = TriggerSource.Manual,
                RunType = runType
            };
            await queue.EnqueueAsync(request, ct);

            string? tenancyName = null;
            if (created.TenancyId.HasValue)
            {
                var tenancy = await tenancyRepository.GetByIdAsync(created.TenancyId.Value, ct);
                tenancyName = tenancy?.Name;
            }
            auditLogger.SnapshotRunTriggered(created.Id, "Manual", tenancyName, currentUser.OrganisationId);
            return Results.AcceptedAtRoute(
                "GetRunById",
                new { id = created.Id },
                created.ToResponse());
        })
        .WithName("TriggerRun")
        .WithSummary("Trigger a new snapshot collection run");

        // GET /api/runs
        group.MapGet("/", async (
            ISnapshotRunRepository runRepository,
            ICurrentUser currentUser,
            CancellationToken ct,
            int count = 20) =>
        {
            count = Math.Clamp(count, 1, 100);
            var runs = await runRepository.GetRecentAsync(currentUser.OrganisationId, count, ct);
            return Results.Ok(runs.Select(r => r.ToResponse()).ToList());
        })
        .WithName("GetRuns")
        .WithSummary("Get recent snapshot runs");

        // GET /api/runs/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            ISnapshotRunRepository runRepository,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await runRepository.GetByIdAsync(id, currentUser.OrganisationId, ct);
            return run is null
                ? Results.NotFound()
                : Results.Ok(run.ToResponse());
        })
        .WithName("GetRunById")
        .WithSummary("Get a snapshot run by ID");

        // DELETE /api/runs/{id}
        // Force=true  → cancel regardless of current status
        // Purge=true  → also remove the run and all its collected data from the DB
        //               (can be used without Force if the run is already in a terminal state)
        group.MapDelete("/{id:guid}", async (
            Guid id,
            [FromBody] DeleteRunRequest? body,
            ISnapshotRunRepository runRepository,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await runRepository.GetByIdAsync(id, currentUser.OrganisationId, ct);
            if (run is null)
                return Results.NotFound();

            var isTerminal = run.Status is RunStatus.Completed or RunStatus.Failed or RunStatus.Cancelled;

            if (body?.Force == true)
            {
                // Force-cancel regardless of status, then optionally purge.
                if (!isTerminal)
                {
                    run.Status = RunStatus.Cancelled;
                    run.CompletedAt = DateTime.UtcNow;
                    await runRepository.UpdateAsync(run, ct);
                }

                if (body.Purge == true)
                {
                    await runRepository.DeleteAsync(run.Id, ct);
                    auditLogger.SnapshotRunPurged(run.Id, currentUser.OrganisationId, currentUser.UserId);
                }

                return Results.NoContent();
            }

            if (run.Status == RunStatus.Pending)
            {
                run.Status = RunStatus.Cancelled;
                run.CompletedAt = DateTime.UtcNow;
                await runRepository.UpdateAsync(run, ct);

                if (body?.Purge == true)
                {
                    await runRepository.DeleteAsync(run.Id, ct);
                    auditLogger.SnapshotRunPurged(run.Id, currentUser.OrganisationId, currentUser.UserId);
                }

                return Results.NoContent();
            }

            if (isTerminal && body?.Purge == true)
            {
                // Run has already finished — allow a straight purge without Force.
                await runRepository.DeleteAsync(run.Id, ct);
                auditLogger.SnapshotRunPurged(run.Id, currentUser.OrganisationId, currentUser.UserId);
                return Results.NoContent();
            }

            return Results.BadRequest(
                "Only pending runs can be cancelled without using the force or purge parameters. " +
                "Use Force=true to cancel a run that is already in progress, " +
                "or Purge=true to remove a completed run.");
        })
        .WithName("DeleteRun")
        .WithSummary("Cancel or purge a snapshot run");

        return app;
    }
}
