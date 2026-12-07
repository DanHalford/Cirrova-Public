public record RegisterRequest(
    string Email,
    string Password,
    string DisplayName,
    string OrganisationName,
    string? SetupToken = null);
