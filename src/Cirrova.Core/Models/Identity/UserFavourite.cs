namespace Cirrova.Core.Models.Identity;

public class UserFavourite
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid OrganisationId { get; set; }
    public FavouriteType Type { get; set; }

    /// <summary>
    /// Identifies the favourited item:
    /// - Resource: ARM resource ID
    /// - ResourceGroup: resource group ARM resource ID
    /// - Subscription: subscription ID (GUID string)
    /// </summary>
    public string ItemKey { get; set; } = string.Empty;

    /// <summary>Cached display name for rendering without an extra lookup.</summary>
    public string? DisplayName { get; set; }

    public DateTime CreatedAt { get; set; }

    public User User { get; set; } = null!;
}
