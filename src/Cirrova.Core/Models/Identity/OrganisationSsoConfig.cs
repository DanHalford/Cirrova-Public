namespace Cirrova.Core.Models.Identity;

public class OrganisationSsoConfig
{
    public Guid OrganisationId { get; set; }
    /// <summary>The Entra Directory (tenant) ID registered by this organisation.</summary>
    public string EntraTenantId { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }

    public Organisation Organisation { get; set; } = null!;
}
