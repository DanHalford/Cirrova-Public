namespace Cirrova.Api.Models.Requests;

public sealed class LoginRequest
{
    public required string Email { get; init; }
    public required string Password { get; init; }
    public Guid? OrganisationId { get; init; }
}
