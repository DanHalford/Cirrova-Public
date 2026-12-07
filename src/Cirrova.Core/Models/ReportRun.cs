using Cirrova.Core.Enums;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Models;

/// <summary>
/// Tracks a single execution of a <see cref="Report"/>. Each run produces a CSV file
/// stored in Azure Blob Storage; the blob path is persisted in <see cref="BlobPath"/>.
/// </summary>
public class ReportRun
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }

    /// <summary>The user who triggered the run, or <c>null</c> if triggered by the scheduler.</summary>
    public Guid? TriggeredByUserId { get; set; }

    public ReportStatus Status { get; set; }

    public DateTime QueuedAt { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public string? ErrorMessage { get; set; }

    /// <summary>Path within the Azure Blob Storage container, e.g. <c>{orgId}/{reportId}/{runId}.csv</c>.</summary>
    public string? BlobPath { get; set; }

    public long? FileSizeBytes { get; set; }
    public int? RowCount { get; set; }

    // Navigation properties
    public Report Report { get; set; } = null!;
    public User? TriggeredBy { get; set; }
}
