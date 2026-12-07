namespace Cirrova.Api.Models.Responses;

public sealed class UserResponse
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? LastLoginAt { get; init; }
    public bool MfaEnabled { get; init; }
    public bool MustChangePassword { get; init; }
    public bool IsDisabled { get; init; }
    public bool IsPlatformAdmin { get; init; }

    /// <summary>IANA time zone id for the user's home time zone. Null means UTC.</summary>
    public string? TimeZoneId { get; init; }

    /// <summary>Whether the user is subscribed to the weekly insight and anomaly digest.</summary>
    public bool WeeklyDigestEnabled { get; init; }
}
