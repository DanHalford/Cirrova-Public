using Cirrova.Core.Enums;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Models;

/// <summary>
/// Represents a saved report definition. The report's data filters are stored as JSON in
/// <see cref="DefinitionJson"/> and the optional delivery schedule in <see cref="ScheduleJson"/>.
/// </summary>
public class Report
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }
    public Guid CreatedByUserId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ReportType ReportType { get; set; }

    /// <summary>JSON-serialised <c>ReportDefinition</c> — filters, date range, etc.</summary>
    public string DefinitionJson { get; set; } = "{}";

    /// <summary>JSON-serialised <c>ReportSchedule</c>, or <c>null</c> when the report is run on-demand only.</summary>
    public string? ScheduleJson { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public Organisation Organisation { get; set; } = null!;
    public User CreatedBy { get; set; } = null!;
    public ICollection<ReportRun> Runs { get; set; } = [];
}
