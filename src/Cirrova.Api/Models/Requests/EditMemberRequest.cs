namespace Cirrova.Api.Models.Requests;

public sealed class EditMemberRequest
{
    /// <summary>New display name, or null to leave unchanged.</summary>
    public string? DisplayName { get; init; }

    /// <summary>New disabled state, or null to leave unchanged.</summary>
    public bool? IsDisabled { get; init; }

    /// <summary>When true, generate a new temporary password and email it to the user.</summary>
    public bool ResetPassword { get; init; }
}
