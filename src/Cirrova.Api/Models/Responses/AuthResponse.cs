namespace Cirrova.Api.Models.Responses;

public sealed class AuthResponse
{
    /// <summary>
    /// "ok" — normal login; "must_change_password" — user must change password before proceeding;
    /// "mfa_required" — TOTP code required (use MfaToken, not Token);
    /// "mfa_setup_required" — organisation enforces MFA and user has not yet set it up;
    /// "org_selection_required" — user belongs to multiple organisations; use OrgPendingToken with POST /api/auth/login/select-org.
    /// </summary>
    public string Status { get; init; } = "ok";
    public string Token { get; init; } = string.Empty;
    public DateTime ExpiresAt { get; init; }
    public UserResponse User { get; init; } = new();
    public OrganisationSummaryResponse Organisation { get; init; } = new();

    /// <summary>Short-lived token used only when Status == "mfa_required". Pass to POST /api/auth/login/mfa.</summary>
    public string? MfaToken { get; init; }

    /// <summary>Short-lived token used only when Status == "org_selection_required". Pass to POST /api/auth/login/select-org.</summary>
    public string? OrgPendingToken { get; init; }

    /// <summary>Populated when Status == "org_selection_required". Lists all organisations the user belongs to.</summary>
    public IReadOnlyList<OrganisationSummaryResponse>? Organisations { get; init; }
}

public sealed class OrganisationSummaryResponse
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Slug { get; init; } = string.Empty;
    public bool IsOwner { get; init; }
    public string DefaultCurrency { get; init; } = "USD";
    public bool EnforceMfa { get; init; }
    public bool HasLogo { get; init; }
}
