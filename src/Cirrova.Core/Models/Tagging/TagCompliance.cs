namespace Cirrova.Core.Models.Tagging;

/// <summary>Mandatory tag compliance across the tenancies a caller can see.</summary>
public record TagComplianceSummary(
    IReadOnlyList<string> RequiredKeys,
    TagComplianceCounts Overall,
    IReadOnlyList<TenancyTagCompliance> Tenancies);

public record TenancyTagCompliance(Guid TenancyId, string TenancyName, TagComplianceCounts Counts);

/// <summary>
/// Counts over taggable resources only (types that cannot carry tags are excluded).
/// <see cref="PerKeyCompliant"/> maps each required key to the number of resources that
/// carry it with a non-blank value.
/// </summary>
public record TagComplianceCounts(
    int TaggableResources,
    int FullyCompliant,
    IReadOnlyDictionary<string, int> PerKeyCompliant,
    int ExcludedNonTaggable);
