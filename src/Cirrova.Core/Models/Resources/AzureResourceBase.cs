namespace Cirrova.Core.Models.Resources;

public abstract class AzureResourceBase
{
    /// <summary>
    /// Stable surrogate identifier generated on first insert, used for URL-based lookups.
    /// Never changes after the resource row is created.
    /// The repository patches this to the existing DB value before issuing an UPDATE,
    /// so the EF WHERE clause targets the correct row.
    /// </summary>
    public Guid Id { get; set; }
    public string SubscriptionId { get; init; } = string.Empty;
    public string SubscriptionName { get; init; } = string.Empty;
    public string ResourceGroup { get; init; } = string.Empty;
    public string ResourceGroupId { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string ArmResourceType { get; init; } = string.Empty;
    public string ResourceTypeFriendly { get; init; } = string.Empty;
    public string Location { get; init; } = string.Empty;
    /// <summary>
    /// Normalised (lower-case, trailing-slash-trimmed) ARM resource ID.
    /// Used to join to <c>ResourceDailyCosts</c> for cost aggregation.
    /// </summary>
    public string ArmResourceId { get; init; } = string.Empty;
    /// <summary>
    /// Tags read from Azure during collection, carried through to
    /// <c>IResourceRepository.BulkUpsertAsync</c>, which writes them to the <c>ResourceTags</c>
    /// table. Not persisted on the resource row and never populated on a resource loaded from
    /// the database — query <c>ResourceTags</c> for those.
    /// </summary>
    public IReadOnlyDictionary<string, string>? CollectedTags { get; init; }
    public string? Properties { get; init; }
    /// <summary>
    /// UTC timestamp when this resource was first observed by Cirrova.
    /// Set on first insert and never overwritten by subsequent upserts.
    /// </summary>
    public DateTime FirstSeenAt { get; set; }

    /// <summary>
    /// UTC timestamp when this resource was detected as no longer present in Azure.
    /// Null for active resources. When set, the resource is excluded from active
    /// dashboards and reporting but its historical cost data is retained.
    /// </summary>
    public DateTime? DeletedAt { get; set; }

    /// <summary>
    /// Parsed expiry date from the tenancy's configured expiry tag (e.g. <c>cirrova-expires</c>).
    /// Null when the tag is absent, the feature is disabled for the tenancy, or the tag value
    /// could not be parsed — see <see cref="ExpiryTagInvalid"/>.
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// True when the tenancy's expiry tag key is present on this resource but its value
    /// could not be parsed as a valid date (<c>yyyy-MM-dd</c> or ISO 8601).
    /// False in all other cases (no tag, valid date, or feature disabled).
    /// </summary>
    public bool ExpiryTagInvalid { get; set; }
}
