namespace Cirrova.Api.Models.Requests;

public sealed class MfaLoginRequest
{
    public required string MfaToken { get; init; }
    public required string Code { get; init; }
}
