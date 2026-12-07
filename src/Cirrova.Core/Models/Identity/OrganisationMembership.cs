namespace Cirrova.Core.Models.Identity;

public class OrganisationMembership
{
    public Guid UserId { get; init; }
    public Guid OrganisationId { get; init; }
    public bool IsOwner { get; set; }
    public DateTime JoinedAt { get; init; }
    public Guid? InvitedByUserId { get; init; }

    public User User { get; init; } = null!;
    public Organisation Organisation { get; init; } = null!;
}
