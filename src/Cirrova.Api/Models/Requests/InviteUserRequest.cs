namespace Cirrova.Api.Models.Requests;

public sealed class InviteUserRequest
{
    public required string Email { get; init; }
    public string? DisplayName { get; init; }
    public bool SsoOnly { get; init; }
}
