using Cirrova.Api.Mapping;
using Cirrova.Api.Models.Responses;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Reporting;
using Microsoft.AspNetCore.Mvc;

namespace Cirrova.Api.Endpoints.Public;

internal static class PublicReportEndpoints
{
    internal static IEndpointRouteBuilder MapPublicReportEndpoints(this IEndpointRouteBuilder v1)
    {
        // GET /api/public/v1/reports
        v1.MapGet("/reports", async (
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var all = await repo.GetAllForOrganisationAsync(currentUser.OrganisationId, ct);
            var total = all.Count;
            var data = all.Skip((page - 1) * pageSize).Take(pageSize).Select(r => r.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListReports")
        .WithSummary("List all report definitions for the org.");

        // GET /api/public/v1/reports/{reportId}
        v1.MapGet("/reports/{reportId:guid}", async (
            Guid reportId,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var report = await repo.GetByIdAsync(reportId, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            return Results.Ok(report.ToResponse());
        })
        .WithName("PublicGetReport")
        .WithSummary("Get report definition details.");

        // GET /api/public/v1/reports/{reportId}/runs
        v1.MapGet("/reports/{reportId:guid}/runs", async (
            Guid reportId,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int page = 1,
            int pageSize = 50) =>
        {
            var report = await repo.GetByIdAsync(reportId, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            pageSize = Math.Clamp(pageSize, 1, 200);
            page = Math.Max(1, page);

            var runs = await repo.GetRunsForReportAsync(reportId, int.MaxValue, ct);
            var total = runs.Count;
            var data = runs.Skip((page - 1) * pageSize).Take(pageSize).Select(r => r.ToResponse()).ToList();

            return Results.Ok(new { data, page, pageSize, total });
        })
        .WithName("PublicListReportRuns")
        .WithSummary("List all executed runs of a report.");

        // GET /api/public/v1/reports/{reportId}/runs/{runId}
        v1.MapGet("/reports/{reportId:guid}/runs/{runId:guid}", async (
            Guid reportId,
            Guid runId,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.ReportId != reportId || run.Report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            return Results.Ok(run.ToResponse());
        })
        .WithName("PublicGetReportRun")
        .WithSummary("Get report run data.");

        // GET /api/public/v1/reports/{reportId}/runs/{runId}/csv
        v1.MapGet("/reports/{reportId:guid}/runs/{runId:guid}/csv", async (
            Guid reportId,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.ReportId != reportId || run.Report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (run.BlobPath is null)
                return Results.Json(new { error = "This run does not have a result file." }, statusCode: 400);

            var fileName = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "csv");
            var sasUri = await storageService.GenerateDownloadUriAsync(run.BlobPath, fileName, ct);

            return Results.Redirect(sasUri.ToString());
        })
        .WithName("PublicDownloadReportRunCsv")
        .WithSummary("Download report run as CSV. Redirects to a short-lived SAS URL.");

        // GET /api/public/v1/reports/{reportId}/runs/{runId}/pdf
        v1.MapGet("/reports/{reportId:guid}/runs/{runId:guid}/pdf", async (
            Guid reportId,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.ReportId != reportId || run.Report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (run.BlobPath is null || run.Status != ReportStatus.Completed)
                return Results.Json(new { error = "This run does not have a completed result." }, statusCode: 400);

            var ctx = await BuildExportContextAsync(run, storageService, orgRepo, userRepo, currentUser.OrganisationId, ct);
            var pdfBytes = ReportPdfGenerator.Generate(ctx);
            var fileName = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "pdf");

            return Results.File(pdfBytes, "application/pdf", fileName);
        })
        .WithName("PublicDownloadReportRunPdf")
        .WithSummary("Download report run as PDF.");

        // GET /api/public/v1/reports/{reportId}/runs/{runId}/xlsx
        v1.MapGet("/reports/{reportId:guid}/runs/{runId:guid}/xlsx", async (
            Guid reportId,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.ReportId != reportId || run.Report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (run.BlobPath is null || run.Status != ReportStatus.Completed)
                return Results.Json(new { error = "This run does not have a completed result." }, statusCode: 400);

            var ctx = await BuildExportContextAsync(run, storageService, orgRepo, userRepo, currentUser.OrganisationId, ct);
            var xlsxBytes = ReportExcelGenerator.Generate(ctx);
            var fileName = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "xlsx");

            return Results.File(xlsxBytes,
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                fileName);
        })
        .WithName("PublicDownloadReportRunXlsx")
        .WithSummary("Download report run as XLSX.");

        // POST /api/public/v1/reports/{reportId}/runs
        v1.MapPost("/reports/{reportId:guid}/runs", async (
            Guid reportId,
            IReportRepository repo,
            IReportQueue queue,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var report = await repo.GetByIdAsync(reportId, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var run = new ReportRun
            {
                Id                = Guid.NewGuid(),
                ReportId          = report.Id,
                TriggeredByUserId = currentUser.UserId,
                Status            = ReportStatus.Pending,
                QueuedAt          = DateTime.UtcNow,
            };

            await repo.CreateRunAsync(run, ct);
            await queue.EnqueueAsync(run.Id, ct);

            auditLogger.ReportRunTriggered(report.Id, report.Name, run.Id, currentUser.OrganisationId, currentUser.UserId);

            return Results.AcceptedAtRoute(
                "PublicGetReportRun",
                new { reportId = report.Id, runId = run.Id },
                run.ToResponse());
        })
        .WithName("PublicTriggerReportRun")
        .WithSummary("Execute a report run. Returns 202 Accepted with Location pointing to the run resource.");

        return v1;
    }

    private static async Task<ReportExportContext> BuildExportContextAsync(
        ReportRun run,
        IReportStorageService storageService,
        IOrganisationRepository orgRepo,
        IUserRepository userRepo,
        Guid organisationId,
        CancellationToken ct)
    {
        var csvContent = await storageService.ReadAsync(run.BlobPath!, ct);
        var lines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var headers = lines.Length > 0 ? lines[0].TrimEnd('\r').Split(',') : [];
        var rows = lines.Skip(1).Select(l => l.TrimEnd('\r').Split(',')).ToList();

        var org = await orgRepo.GetByIdAsync(organisationId, ct);
        var logo = await orgRepo.GetLogoAsync(organisationId, ct);

        string generatedBy = "Unknown";
        if (run.TriggeredByUserId is not null)
        {
            var user = await userRepo.GetByIdAsync(run.TriggeredByUserId.Value, ct);
            generatedBy = user?.DisplayName ?? "Unknown user";
        }

        return new ReportExportContext(
            OrganisationName: org?.Name ?? "Cirrova",
            LogoData:         logo?.Data,
            ReportName:       run.Report.Name,
            GeneratedBy:      generatedBy,
            GeneratedAt:      run.CompletedAt ?? run.QueuedAt,
            Headers:          headers,
            Rows:             rows);
    }

    private static string SanitiseFileName(string reportName, DateTime date, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = string.Concat(reportName.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrWhiteSpace(safe)) safe = "report";
        return $"{safe}_{date:yyyy-MM-dd}.{extension}";
    }
}
