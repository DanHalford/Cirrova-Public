using Cirrova.Core.Models.Reporting;

namespace Cirrova.Api.Models.Requests;

public record UpdateReportRequest(
    string? Name,
    string? Description,
    ReportDefinition? Definition,
    ReportSchedule? Schedule,
    bool? IsEnabled,
    bool ClearSchedule = false
);
