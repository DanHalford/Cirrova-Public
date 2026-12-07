using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Cirrova.Api.Models.Requests;
using Cirrova.Api.Models.Responses;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Reporting;
using Cirrova.Infrastructure.Reporting;

namespace Cirrova.Api.Endpoints;

public static class ReportEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization();

        // -----------------------------------------------------------------------
        // GET /api/reports
        // -----------------------------------------------------------------------
        group.MapGet("/", async (
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var reports = await repo.GetAllForOrganisationAsync(currentUser.OrganisationId, ct);
            return Results.Ok(reports.Select(r => r.ToResponse()).ToList());
        })
        .WithName("GetReports")
        .WithSummary("List all reports for the current organisation");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}", async (
            Guid id,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var report = await repo.GetByIdAsync(id, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            return Results.Ok(report.ToResponse());
        })
        .WithName("GetReportById")
        .WithSummary("Get a report definition by ID");

        // -----------------------------------------------------------------------
        // POST /api/reports
        // -----------------------------------------------------------------------
        group.MapPost("/", async (
            CreateReportRequest body,
            IReportRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            CancellationToken ct) =>
        {
            if (!await HasReportWriteAccessAsync(currentUser, orgRepo, ct))
                return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (OrgLicenceEntitlements.GetEnforcementLevel(org) == LicenceEnforcementLevel.TrialGrace)
                return Results.Problem("New reports cannot be created while your trial has expired. Please upgrade to continue.", statusCode: 402);

            if (string.IsNullOrWhiteSpace(body.Name))
                return Results.BadRequest("Name is required.");

            var scopeError = await ValidateDefinitionScopeAsync(
                body.Definition, currentUser, orgRepo, tenancyRepo, ct);
            if (scopeError is not null)
                return Results.BadRequest(scopeError);

            if (ValidateDefinition(body.ReportType, body.Definition) is { } definitionError)
                return Results.BadRequest(definitionError);

            var report = new Report
            {
                Id               = Guid.NewGuid(),
                OrganisationId   = currentUser.OrganisationId,
                CreatedByUserId  = currentUser.UserId,
                Name             = body.Name.Trim(),
                Description      = body.Description?.Trim(),
                ReportType       = body.ReportType,
                DefinitionJson   = JsonSerializer.Serialize(body.Definition ?? new ReportDefinition()),
                ScheduleJson     = body.Schedule is not null
                                     ? JsonSerializer.Serialize(body.Schedule)
                                     : null,
                IsEnabled        = true,
            };

            var created = await repo.CreateAsync(report, ct);

            auditLogger.ReportCreated(created.Id, created.Name, currentUser.OrganisationId, currentUser.UserId);
            return Results.CreatedAtRoute(
                "GetReportById",
                new { id = created.Id },
                created.ToResponse());
        })
        .WithName("CreateReport")
        .WithSummary("Create a new report definition. Requires org owner, tenancy admin, or tenancy editor role.");

        // -----------------------------------------------------------------------
        // PUT /api/reports/{id}
        // -----------------------------------------------------------------------
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateReportRequest body,
            IReportRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            CancellationToken ct) =>
        {
            if (!await HasReportWriteAccessAsync(currentUser, orgRepo, ct))
                return Results.Forbid();

            var report = await repo.GetByIdAsync(id, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var scopeError = await ValidateDefinitionScopeAsync(
                body.Definition, currentUser, orgRepo, tenancyRepo, ct);
            if (scopeError is not null)
                return Results.BadRequest(scopeError);

            if (body.Name is not null)        report.Name        = body.Name.Trim();
            if (body.Description is not null) report.Description = body.Description.Trim();
            if (body.IsEnabled is not null)   report.IsEnabled   = body.IsEnabled.Value;

            if (body.Definition is not null)
            {
                if (ValidateDefinition(report.ReportType, body.Definition) is { } definitionError)
                    return Results.BadRequest(definitionError);
                report.DefinitionJson = JsonSerializer.Serialize(body.Definition);
            }

            if (body.ClearSchedule)
                report.ScheduleJson = null;
            else if (body.Schedule is not null)
                report.ScheduleJson = JsonSerializer.Serialize(body.Schedule);

            await repo.UpdateAsync(report, ct);
            return Results.NoContent();
        })
        .WithName("UpdateReport")
        .WithSummary("Update a report definition");

        // -----------------------------------------------------------------------
        // DELETE /api/reports/{id}
        // -----------------------------------------------------------------------
        group.MapDelete("/{id:guid}", async (
            Guid id,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!await HasReportWriteAccessAsync(currentUser, orgRepo, ct))
                return Results.Forbid();

            var report = await repo.GetByIdAsync(id, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            // Best-effort blob cleanup — delete runs' blobs before removing DB rows
            var runs = await repo.GetRunsForReportAsync(id, int.MaxValue, ct);
            foreach (var run in runs.Where(r => r.BlobPath is not null))
            {
                try { await storageService.DeleteAsync(run.BlobPath!, ct); }
                catch { /* non-fatal */ }
            }

            await repo.DeleteAsync(id, ct);
            auditLogger.ReportDeleted(report.Id, report.Name, currentUser.OrganisationId, currentUser.UserId);
            return Results.NoContent();
        })
        .WithName("DeleteReport")
        .WithSummary("Delete a report and all its run history");

        // -----------------------------------------------------------------------
        // POST /api/reports/{id}/run  — trigger an on-demand run
        // -----------------------------------------------------------------------
        group.MapPost("/{id:guid}/run", async (
            Guid id,
            IReportRepository repo,
            IReportQueue queue,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var report = await repo.GetByIdAsync(id, ct);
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
                "GetReportRunById",
                new { id = report.Id, runId = run.Id },
                run.ToResponse());
        })
        .WithName("TriggerReportRun")
        .WithSummary("Trigger an on-demand run for a report");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs", async (
            Guid id,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int take = 20) =>
        {
            var report = await repo.GetByIdAsync(id, ct);
            if (report is null || report.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            take = Math.Clamp(take, 1, 100);
            var runs = await repo.GetRunsForReportAsync(id, take, ct);
            return Results.Ok(runs.Select(r => r.ToResponse()).ToList());
        })
        .WithName("GetReportRuns")
        .WithSummary("List recent runs for a report");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs/{runId}
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs/{runId:guid}", async (
            Guid id,
            Guid runId,
            IReportRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.Report.OrganisationId != currentUser.OrganisationId || run.ReportId != id)
                return Results.NotFound();

            return Results.Ok(run.ToResponse());
        })
        .WithName("GetReportRunById")
        .WithSummary("Get a specific report run");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs/{runId}/download
        // Returns a short-lived SAS URL to download the CSV result.
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs/{runId:guid}/download", async (
            Guid id,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.Report.OrganisationId != currentUser.OrganisationId || run.ReportId != id)
                return Results.NotFound();

            if (run.BlobPath is null)
                return Results.BadRequest("This run does not have a result file.");

            var fileName = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "csv");
            var sasUri   = await storageService.GenerateDownloadUriAsync(run.BlobPath, fileName, ct);
            return Results.Ok(new { url = sasUri.ToString() });
        })
        .WithName("DownloadReportRun")
        .WithSummary("Returns a short-lived SAS download URL for the run's CSV result");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs/{runId}/download/pdf
        // Generates and streams a PDF of the run result (on-demand).
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs/{runId:guid}/download/pdf", async (
            Guid id,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.Report.OrganisationId != currentUser.OrganisationId || run.ReportId != id)
                return Results.NotFound();

            if (run.BlobPath is null || run.Status != ReportStatus.Completed)
                return Results.BadRequest("This run does not have a completed result.");

            var ctx = await BuildExportContextAsync(run, storageService, orgRepo, userRepo,
                currentUser.OrganisationId, ct);

            var pdfBytes = ReportPdfGenerator.Generate(ctx);
            var fileName = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "pdf");

            return Results.File(pdfBytes, "application/pdf", fileName);
        })
        .WithName("DownloadReportRunPdf")
        .WithSummary("Generates and returns the run result as a PDF file");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs/{runId}/download/xlsx
        // Generates and streams an Excel workbook of the run result (on-demand).
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs/{runId:guid}/download/xlsx", async (
            Guid id,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            IOrganisationRepository orgRepo,
            IUserRepository userRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.Report.OrganisationId != currentUser.OrganisationId || run.ReportId != id)
                return Results.NotFound();

            if (run.BlobPath is null || run.Status != ReportStatus.Completed)
                return Results.BadRequest("This run does not have a completed result.");

            var ctx = await BuildExportContextAsync(run, storageService, orgRepo, userRepo,
                currentUser.OrganisationId, ct);

            var xlsxBytes = ReportExcelGenerator.Generate(ctx);
            var fileName  = SanitiseFileName(run.Report.Name, run.CompletedAt ?? run.QueuedAt, "xlsx");
            const string contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

            return Results.File(xlsxBytes, contentType, fileName);
        })
        .WithName("DownloadReportRunXlsx")
        .WithSummary("Generates and returns the run result as an Excel workbook");

        // -----------------------------------------------------------------------
        // GET /api/reports/{id}/runs/{runId}/data
        // Returns CSV data as structured JSON for interactive display (max 500 rows).
        // -----------------------------------------------------------------------
        group.MapGet("/{id:guid}/runs/{runId:guid}/data", async (
            Guid id,
            Guid runId,
            IReportRepository repo,
            [FromServices] IReportStorageService storageService,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            var run = await repo.GetRunByIdAsync(runId, ct);
            if (run is null || run.Report.OrganisationId != currentUser.OrganisationId || run.ReportId != id)
                return Results.NotFound();

            if (run.BlobPath is null)
                return Results.BadRequest("This run does not have a result file.");

            var csvContent = await storageService.ReadAsync(run.BlobPath, ct);
            var (columns, rows, totalRows) = ParseCsvToJson(csvContent, maxRows: 500);

            return Results.Ok(new
            {
                columns,
                rows,
                totalRows,
                truncated = totalRows > rows.Count
            });
        })
        .WithName("GetReportRunData")
        .WithSummary("Returns the run's CSV data as structured JSON for interactive preview (max 500 rows)");

        return app;
    }

    // -----------------------------------------------------------------------
    // CSV parsing helpers
    // -----------------------------------------------------------------------

    private record ColumnDefinition(string Name, string Type);

    private static (List<ColumnDefinition> Columns, List<string[]> Rows, int TotalRows) ParseCsvToJson(
        string csvContent, int maxRows = 500)
    {
        var allLines = csvContent.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (allLines.Length == 0)
            return ([], [], 0);

        var headers = SplitCsvLine(allLines[0].TrimEnd('\r'));
        var dataLines = allLines.Skip(1)
                                .Select(l => l.TrimEnd('\r'))
                                .Where(l => l.Length > 0)
                                .ToArray();

        var totalRows = dataLines.Length;
        var parsedRows = dataLines.Take(maxRows).Select(SplitCsvLine).ToArray();

        var columns = headers.Select((h, i) =>
        {
            var colValues = parsedRows.Select(r => i < r.Length ? r[i] : "").ToArray();
            return new ColumnDefinition(h, InferColumnType(colValues));
        }).ToList();

        return (columns, [.. parsedRows], totalRows);
    }

    private static string[] SplitCsvLine(string line)
    {
        var fields = new List<string>();
        var i = 0;
        while (i < line.Length)
        {
            if (line[i] == '"')
            {
                i++; // skip opening quote
                var sb = new StringBuilder();
                while (i < line.Length)
                {
                    if (line[i] == '"' && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        sb.Append('"');
                        i += 2;
                    }
                    else if (line[i] == '"')
                    {
                        i++; // skip closing quote
                        break;
                    }
                    else
                    {
                        sb.Append(line[i++]);
                    }
                }
                fields.Add(sb.ToString());
                if (i < line.Length && line[i] == ',') i++;
            }
            else
            {
                var end = line.IndexOf(',', i);
                if (end == -1)
                {
                    fields.Add(line[i..]);
                    break;
                }
                fields.Add(line[i..end]);
                i = end + 1;
            }
        }
        return [.. fields];
    }

    private static string InferColumnType(string[] values)
    {
        var nonEmpty = values.Where(v => !string.IsNullOrWhiteSpace(v)).ToArray();
        if (nonEmpty.Length == 0) return "string";

        if (nonEmpty.All(v => decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out _)))
            return "number";

        if (nonEmpty.All(v => DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)))
            return "date";

        return "string";
    }

    // -----------------------------------------------------------------------
    // Export helpers (PDF / Excel)
    // -----------------------------------------------------------------------

    private static async Task<ReportExportContext> BuildExportContextAsync(
        ReportRun run,
        IReportStorageService storageService,
        IOrganisationRepository orgRepo,
        IUserRepository userRepo,
        Guid organisationId,
        CancellationToken ct)
    {
        // Read CSV from blob storage
        var csvContent = await storageService.ReadAsync(run.BlobPath!, ct);

        // Parse all rows (no 500-row preview cap for export)
        var (columns, rows, _) = ParseCsvToJson(csvContent, maxRows: int.MaxValue);
        var headers = columns.Select(c => c.Name).ToArray();

        // Organisation name and logo
        var org      = await orgRepo.GetByIdAsync(organisationId, ct);
        var orgName  = org?.Name ?? "Cirrova";
        var logo     = await orgRepo.GetLogoAsync(organisationId, ct);
        var logoData = logo?.Data;

        // Resolve the user who triggered this run
        string generatedBy;
        if (run.TriggeredByUserId is not null)
        {
            var user = await userRepo.GetByIdAsync(run.TriggeredByUserId.Value, ct);
            generatedBy = user?.DisplayName ?? "Unknown user";
        }
        else
        {
            generatedBy = "Scheduled";
        }

        return new ReportExportContext(
            OrganisationName: orgName,
            LogoData:         logoData,
            ReportName:       run.Report.Name,
            GeneratedBy:      generatedBy,
            GeneratedAt:      run.CompletedAt ?? run.QueuedAt,
            Headers:          headers,
            Rows:             rows);
    }

    /// <summary>
    /// Returns a safe file name like "Cost by Resource_2025-06-01.pdf",
    /// stripping characters that are invalid in file names.
    /// </summary>
    private static string SanitiseFileName(string reportName, DateTime date, string extension)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe    = string.Concat(reportName.Select(c => invalid.Contains(c) ? '_' : c)).Trim();
        if (string.IsNullOrWhiteSpace(safe)) safe = "report";
        return $"{safe}_{date:yyyy-MM-dd}.{extension}";
    }

    /// <summary>Returns an error message when the definition cannot work for the report type, else null.</summary>
    private static string? ValidateDefinition(ReportType type, ReportDefinition? definition) => type switch
    {
        ReportType.ResourcesByTag when string.IsNullOrWhiteSpace(definition?.TagKey)
            => "A tag key is required for a Resources by Tag report.",
        _ => null
    };

    // -----------------------------------------------------------------------
    // Access helpers
    // -----------------------------------------------------------------------

    /// <summary>
    /// Checks that a report definition only names tenancies and subscriptions the caller may
    /// access. Returns <c>null</c> when the definition is acceptable, otherwise a message
    /// describing why it was rejected.
    /// </summary>
    /// <remarks>
    /// <c>ReportExecutionService</c> constrains every run to the organisation that owns the
    /// report regardless of what the definition says, so this is defence in depth. Its value is
    /// that it rejects the write outright: without it an out-of-scope ID is accepted, and the
    /// report then runs to completion producing a silently empty result with no explanation.
    /// </remarks>
    private static async Task<string?> ValidateDefinitionScopeAsync(
        ReportDefinition? definition,
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        ITenancyRepository tenancyRepo,
        CancellationToken ct)
    {
        if (definition is null) return null;

        var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);

        if (definition.TenancyIds?.Length > 0 && definition.TenancyIds.Except(allowedTenancyIds).Any())
            return "One or more of the selected tenancies is not available to you.";

        if (definition.SubscriptionIds?.Length > 0)
        {
            // Scope the lookup to the definition's own tenancies when it names them, so a
            // subscription is only accepted if it sits under a tenancy the report covers.
            var lookupTenancyIds = definition.TenancyIds?.Length > 0
                ? definition.TenancyIds
                : [.. allowedTenancyIds];

            var allowedSubscriptionIds = (await tenancyRepo.GetSubscriptionsAsync(lookupTenancyIds, ct))
                .Select(sub => sub.SubscriptionId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (definition.SubscriptionIds.Any(subId => !allowedSubscriptionIds.Contains(subId)))
                return "One or more of the selected subscriptions is not available to you.";
        }

        return null;
    }

    /// <summary>
    /// Returns true if the user is allowed to create, edit, or delete reports.
    /// Org owners and users with Admin or Editor role on any tenancy may write reports.
    /// Viewers are read-only.
    /// </summary>
    private static async Task<bool> HasReportWriteAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        CancellationToken ct)
    {
        if (currentUser.IsOrgOwner) return true;

        var memberships = await orgRepo.GetTenancyMembershipsForUserAsync(currentUser.UserId, currentUser.OrganisationId, ct);
        return memberships.Any(m => m.Role is TenancyRole.Admin or TenancyRole.Editor);
    }
}
