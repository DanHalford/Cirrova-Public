namespace Cirrova.Api.Models.Responses;

public sealed class OrganisationResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public bool IsEnabled { get; init; }
    public DateTime CreatedAt { get; init; }
    public string DefaultCurrency { get; init; } = "USD";
    public bool EnforceMfa { get; init; }
    public bool HasLogo { get; init; }
    public string LicenceLevel { get; init; } = "None";
    public IReadOnlyList<MemberResponse> Members { get; init; } = [];
}

public sealed class MemberResponse
{
    public Guid UserId { get; init; }
    public string Email { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public bool IsOwner { get; init; }
    public DateTime JoinedAt { get; init; }
    public DateTime? LastSeenAt { get; init; }
    /// <summary>"Local" for password-based accounts, "SsoOnly" for accounts without a password.</summary>
    public string AccountType { get; init; } = "Local";
    public bool MfaEnabled { get; init; }
    public bool IsDisabled { get; init; }
    /// <summary>True when the user has a pending invitation token that has not yet been accepted.</summary>
    public bool HasPendingInvitation { get; init; }
}
