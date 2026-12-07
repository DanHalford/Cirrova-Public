using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Reporting;

/// <summary>
/// Serialised as JSON into <c>Report.ScheduleJson</c>. Describes when a report runs
/// automatically and who receives the notification email.
/// </summary>
public class ReportSchedule
{
    /// <summary>How often the report should run.</summary>
    public ReportFrequency Frequency { get; set; }

    /// <summary>
    /// Day of the week on which a <see cref="ReportFrequency.Weekly"/> report runs.
    /// 0 = Sunday … 6 = Saturday. Ignored for other frequencies.
    /// </summary>
    public int? DayOfWeek { get; set; }

    /// <summary>
    /// Day of the month (1–28) on which a <see cref="ReportFrequency.Monthly"/> report runs.
    /// Clamped to 28 to avoid end-of-month edge cases. Ignored for other frequencies.
    /// </summary>
    public int? DayOfMonth { get; set; }

    /// <summary>UTC hour (0–23) at which the report is triggered.</summary>
    public int HourUtc { get; set; }

    /// <summary>IDs of organisation members who will receive the notification email when the report completes.</summary>
    public Guid[] RecipientUserIds { get; set; } = [];

    /// <summary>File formats to attach to the notification email. Defaults to CSV when empty or not specified.</summary>
    public ReportAttachmentFormat[] AttachmentFormats { get; set; } = [ReportAttachmentFormat.Csv];
}
