using Cirrova.Core.Enums;

namespace Cirrova.Core.Collection;

public record CollectionRequest
{
    public Guid RunId { get; init; }
    public Guid? OrganisationId { get; init; }
    public Guid? TenancyId { get; init; }
    public TriggerSource TriggerSource { get; init; }
    public RunType RunType { get; init; } = RunType.Standard;

    /// <summary>
    /// When set, the collection worker will wait until this UTC time before processing the request.
    /// Used to delay runs that should not start immediately (e.g. deep-history runs triggered at
    /// tenancy creation, where Azure subscription discovery may not yet be ready).
    /// </summary>
    public DateTime? ScheduledAfter { get; init; }

    /// <summary>
    /// Shifts the cost-data query window into the past by this many days.
    /// A value of 0 (default) queries the most recent 30 days; 30 queries days 30–60 ago; 60 queries days 60–90 ago.
    /// Only meaningful for <see cref="RunType.DeepHistory"/> runs.
    /// </summary>
    public int CostWindowOffsetDays { get; init; } = 0;
}
