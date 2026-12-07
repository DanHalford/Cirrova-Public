namespace Cirrova.Api.Models.Requests;

public sealed class CreateApiKeyRequest
{
    public required string Name { get; init; }
    public DateTime? ExpiresAt { get; init; }
}
