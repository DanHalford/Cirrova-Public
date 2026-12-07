namespace Cirrova.Core.Models.Tagging;

/// <summary>
/// A tag key that an organisation requires on every taggable resource (e.g. <c>owner</c>,
/// <c>platform</c>). The set of rows for an organisation is its mandatory tag policy.
/// Cirrova evaluates the policy against collected data; it never writes tags back to Azure.
/// </summary>
public class RequiredTag
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }

    /// <summary>Tag key, matched case-insensitively against resource tags.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Optional guidance shown to users, e.g. "Email address of the accountable owner".</summary>
    public string? Description { get; set; }

    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; }
}
