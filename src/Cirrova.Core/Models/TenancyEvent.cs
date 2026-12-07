using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

/// <summary>
/// An event marker that annotates the cost timeline with a named real-world activity
/// (deployment, product launch, advertising campaign, incident, etc.).
/// Scoped to a tenancy so it appears on all cost views within that tenancy context.
/// </summary>
public class TenancyEvent
{
    public Guid Id { get; set; }

    public Guid TenancyId { get; set; }

    /// <summary>The UTC date/time at which the event occurred.</summary>
    public DateTime OccurredAt { get; set; }

    /// <summary>Short label shown on the chart marker (max 200 chars).</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional longer description shown in the marker tooltip.</summary>
    public string? Description { get; set; }

    public EventCategory Category { get; set; }

    /// <summary>
    /// Optional tag key/value that scopes this event to resources or resource groups
    /// carrying a matching Azure tag. When null the event is universal.
    /// </summary>
    public string? TagKey { get; set; }
    public string? TagValue { get; set; }

    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
