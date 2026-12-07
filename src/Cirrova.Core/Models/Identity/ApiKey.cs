namespace Cirrova.Core.Models.Identity;

public class ApiKey
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid OrganisationId { get; init; }
    public string Name { get; set; } = string.Empty;
    public string KeyHash { get; init; } = string.Empty;
    public string KeyPrefix { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? ExpiresAt { get; init; }
    public DateTime? LastUsedAt { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAt { get; set; }

    public User User { get; init; } = null!;
}
