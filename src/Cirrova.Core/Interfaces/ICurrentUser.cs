namespace Cirrova.Core.Interfaces;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }
    Guid UserId { get; }
    Guid OrganisationId { get; }
    bool IsOrgOwner { get; }
    bool IsPlatformAdmin { get; }
}
