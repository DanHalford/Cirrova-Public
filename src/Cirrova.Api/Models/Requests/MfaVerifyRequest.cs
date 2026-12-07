namespace Cirrova.Api.Models.Requests;

public sealed class MfaVerifyRequest
{
    public required string Code { get; init; }
}
