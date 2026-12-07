using Cirrova.Core.Enums;

namespace Cirrova.Core.Models.Identity;

public class TenancyMembership
{
    public Guid UserId { get; init; }
    public Guid TenancyId { get; init; }
    public TenancyRole Role { get; set; }
    public DateTime GrantedAt { get; init; }
    public Guid? GrantedByUserId { get; init; }

    public User User { get; init; } = null!;
    public AzureTenancy Tenancy { get; init; } = null!;
}
