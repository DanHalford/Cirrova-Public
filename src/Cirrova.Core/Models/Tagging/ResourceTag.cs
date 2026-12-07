namespace Cirrova.Core.Models.Tagging;

/// <summary>
/// One tag (key/value pair) on one Azure resource. This is the only store of resource tags:
/// tag filtering, tag reports, budgets, mandatory tag compliance and the resource API all read
/// it. Rows are written by <c>IResourceRepository.BulkUpsertAsync</c> from the tags collected
/// from Azure, and kept when a resource is soft-deleted. Azure-internal <c>hidden-link:</c>
/// tags are stored too and stripped at display time.
/// </summary>
/// <remarks>
/// There is deliberately no foreign key to the resource: the resource hierarchy is mapped
/// Table-per-Concrete-Type, so there is no single table to reference. Rows are keyed on the
/// normalised (lower-case) ARM resource ID instead, the same natural key used by the cost tables.
/// </remarks>
public class ResourceTag
{
    public long Id { get; set; }

    /// <summary>Normalised ARM resource ID of the tagged resource.</summary>
    public string ArmResourceId { get; set; } = string.Empty;

    /// <summary>Tag key. Compared case-insensitively, matching Azure.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Tag value. May be empty; an empty value is treated as "missing" by tag policy checks.</summary>
    public string Value { get; set; } = string.Empty;
}
