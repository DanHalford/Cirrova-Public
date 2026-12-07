using Cirrova.Core.Enums;
using Cirrova.Core.Models;
using Cirrova.Core.Models.Reporting;
using System.Text.Json;

namespace Cirrova.Api.Models.Responses;

public record ReportResponse(
    Guid Id,
    string Name,
    string? Description,
    ReportType ReportType,
    ReportDefinition Definition,
    ReportSchedule? Schedule,
    bool IsEnabled,
    string CreatedByDisplayName,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    ReportRunResponse? LastRun
);

public static class ReportMappingExtensions
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static ReportResponse ToResponse(this Report report)
    {
        var definition = string.IsNullOrWhiteSpace(report.DefinitionJson)
            ? new ReportDefinition()
            : JsonSerializer.Deserialize<ReportDefinition>(report.DefinitionJson, JsonOptions)
              ?? new ReportDefinition();

        var schedule = string.IsNullOrWhiteSpace(report.ScheduleJson)
            ? null
            : JsonSerializer.Deserialize<ReportSchedule>(report.ScheduleJson, JsonOptions);

        var lastRun = report.Runs.MaxBy(r => r.QueuedAt);

        return new ReportResponse(
            report.Id,
            report.Name,
            report.Description,
            report.ReportType,
            definition,
            schedule,
            report.IsEnabled,
            report.CreatedBy?.DisplayName ?? string.Empty,
            report.CreatedAt,
            report.UpdatedAt,
            lastRun?.ToResponse());
    }
}
