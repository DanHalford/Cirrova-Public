namespace Cirrova.Api.Models.Requests;

public sealed class UpdateMemberRoleRequest
{
    public required bool IsOwner { get; init; }
}
