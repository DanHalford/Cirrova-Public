using Cirrova.Core.Enums;
using Cirrova.Core.Models.Reporting;

namespace Cirrova.Api.Models.Requests;

public record CreateReportRequest(
    string Name,
    string? Description,
    ReportType ReportType,
    ReportDefinition Definition,
    ReportSchedule? Schedule
);
