namespace Cirrova.Core.Models;

/// <summary>
/// Filter and sort criteria for resource list queries.
/// All properties are optional; unset properties apply no restriction.
/// </summary>
public record ResourceFilter(
    string? SubscriptionId = null,
    string? ResourceGroup = null,
    /// <summary>Matches against either <c>ArmResourceType</c> or <c>ResourceTypeFriendly</c>.</summary>
    string? ResourceType = null,
    string? Location = null,
    /// <summary>Case-insensitive substring match on resource name.</summary>
    string? Search = null,
    decimal? MinMonthlyCost = null,
    decimal? MaxMonthlyCost = null,
    /// <summary>
    /// Field to sort by. Accepted values: <c>name</c>, <c>resourcetype</c>,
    /// <c>resourcegroup</c>, <c>location</c>, <c>estimatedmonthlycost</c>.
    /// Defaults to <c>resourcetype</c>.
    /// </summary>
    string SortBy = "resourcetype",
    /// <summary>Sort direction: <c>asc</c> or <c>desc</c>. Defaults to <c>asc</c>.</summary>
    string SortDir = "asc",
    /// <summary>When set, restricts results to resources belonging to subscriptions under this tenancy.</summary>
    Guid? TenancyId = null,
    /// <summary>When true, only returns resources that have no tags.</summary>
    bool UntaggedOnly = false,
    /// <summary>When set, only returns resources that have a tag with this key.</summary>
    string? TagKey = null,
    /// <summary>When set alongside <see cref="TagKey"/>, only returns resources whose matching tag has this value.</summary>
    string? TagValue = null,
    /// <summary>When true, only returns resources first seen within the last 7 days.</summary>
    bool NewOnly = false,
    /// <summary>When true, only returns resources where <c>ExpiresAt</c> is in the past.</summary>
    bool ExpiredOnly = false,
    /// <summary>When set, only returns resources whose <c>ExpiresAt</c> falls within this many days from now (and is not already past).</summary>
    int? ExpiringWithinDays = null,
    /// <summary>When set, only returns resources whose <c>ExpiresAt</c> is on or before this date (includes already-expired resources).</summary>
    DateTime? ExpireBefore = null,
    /// <summary>
    /// When set (non-null), restricts results to resources belonging to tenancies in this list.
    /// An empty list means the caller has access to no tenancies and the result will always be empty.
    /// A null value means no tenancy restriction (org owners).
    /// </summary>
    IReadOnlyList<Guid>? AllowedTenancyIds = null,
    /// <summary>
    /// When true, includes resources deleted within the last 30 days alongside active resources.
    /// Deleted resources have their last-30-day cost computed directly from <c>ResourceDailyCosts</c>
    /// (they are excluded from the pre-computed cost summary view).
    /// </summary>
    bool IncludeDeleted = false,
    /// <summary>
    /// When set, only returns resources that are missing this tag (key absent or value blank).
    /// Resource types that cannot carry tags are excluded.
    /// </summary>
    string? MissingTagKey = null
);
