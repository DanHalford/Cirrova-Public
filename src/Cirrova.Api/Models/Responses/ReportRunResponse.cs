using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Api.Models.Responses;

public record ReportRunResponse(
    Guid Id,
    Guid ReportId,
    ReportStatus Status,
    string? TriggeredByDisplayName,
    DateTime QueuedAt,
    DateTime? StartedAt,
    DateTime? CompletedAt,
    string? ErrorMessage,
    bool HasResult,
    long? FileSizeBytes,
    int? RowCount
);

public static class ReportRunMappingExtensions
{
    public static ReportRunResponse ToResponse(this ReportRun run) =>
        new(
            run.Id,
            run.ReportId,
            run.Status,
            run.TriggeredBy?.DisplayName,
            run.QueuedAt,
            run.StartedAt,
            run.CompletedAt,
            run.ErrorMessage,
            run.BlobPath is not null,
            run.FileSizeBytes,
            run.RowCount);
}
