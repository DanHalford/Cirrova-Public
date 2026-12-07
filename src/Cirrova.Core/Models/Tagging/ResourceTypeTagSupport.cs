namespace Cirrova.Core.Models.Tagging;

/// <summary>
/// Reference data recording whether an ARM resource type can carry tags. Types that cannot are
/// excluded from every tag policy, compliance count and "missing tags" report. Types with no
/// row are assumed to be taggable.
/// </summary>
/// <remarks>
/// Rows are seeded from Microsoft's published "Tag support for Azure resources" list
/// (<see cref="SourceMicrosoft"/>). The organisation owner can override an entry
/// (<see cref="SourceAdmin"/>); the seeder never overwrites an admin override.
/// </remarks>
public class ResourceTypeTagSupport
{
    public const string SourceMicrosoft = "Microsoft";
    public const string SourceAdmin = "Admin";

    /// <summary>Lower-case ARM resource type, e.g. <c>microsoft.compute/virtualmachines</c>.</summary>
    public string ArmResourceType { get; set; } = string.Empty;

    public bool SupportsTags { get; set; }

    /// <summary><see cref="SourceMicrosoft"/> or <see cref="SourceAdmin"/>.</summary>
    public string Source { get; set; } = SourceMicrosoft;

    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; set; }
}
