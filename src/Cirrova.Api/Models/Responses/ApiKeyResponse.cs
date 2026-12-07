namespace Cirrova.Api.Models.Responses;

public class ApiKeyResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string KeyPrefix { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public DateTime? LastUsedAt { get; init; }
}

public sealed class ApiKeyCreatedResponse : ApiKeyResponse
{
    public string Key { get; init; } = string.Empty;
}
