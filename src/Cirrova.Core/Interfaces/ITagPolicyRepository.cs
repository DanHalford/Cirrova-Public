using Cirrova.Core.Models.Tagging;

namespace Cirrova.Core.Interfaces;

/// <summary>Persistence for mandatory tag policy and the resource-type tag support reference list.</summary>
public interface ITagPolicyRepository
{
    Task<IReadOnlyList<RequiredTag>> GetRequiredTagsAsync(Guid organisationId, CancellationToken ct = default);

    /// <summary>
    /// Replaces the organisation's required tag list. Keys are trimmed and de-duplicated
    /// case-insensitively; blank keys are dropped. Order of the input is preserved.
    /// </summary>
    Task<IReadOnlyList<RequiredTag>> ReplaceRequiredTagsAsync(
        Guid organisationId, IReadOnlyList<(string Key, string? Description)> tags, CancellationToken ct = default);

    /// <summary>All reference entries, optionally restricted to a search term and/or to non-taggable types.</summary>
    Task<IReadOnlyList<ResourceTypeTagSupport>> GetTypeSupportAsync(
        string? search = null, bool? supportsTags = null, CancellationToken ct = default);

    /// <summary>Lower-case ARM types that cannot carry tags.</summary>
    Task<IReadOnlySet<string>> GetNonTaggableTypesAsync(CancellationToken ct = default);

    /// <summary>Creates or updates an admin override for a resource type.</summary>
    Task<ResourceTypeTagSupport> SetOverrideAsync(
        string armResourceType, bool supportsTags, string? notes, CancellationToken ct = default);

    /// <summary>
    /// Removes an admin override so the entry reverts to the Microsoft seed value on the next
    /// seed run. Returns false if there was no override.
    /// </summary>
    Task<bool> ClearOverrideAsync(string armResourceType, CancellationToken ct = default);

    /// <summary>
    /// Compliance of active resources in the given tenancies against <paramref name="requiredKeys"/>.
    /// Tenancies are expected to be already restricted to those the caller may see.
    /// </summary>
    Task<TagComplianceSummary> GetComplianceAsync(
        IReadOnlyList<Guid> tenancyIds, IReadOnlyList<string> requiredKeys, CancellationToken ct = default);
}
