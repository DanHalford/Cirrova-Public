using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface ITokenService
{
    TokenResult IssueToken(User user, Organisation organisation, bool isOwner);

    /// <summary>Issues a full token for a platform admin who has no organisation context.</summary>
    TokenResult IssuePlatformAdminToken(User user);

    /// <summary>
    /// Issues a short-lived, limited-scope JWT used exclusively for the MFA verification step.
    /// The token contains the user ID but no organisation claims, and expires in 5 minutes.
    /// </summary>
    TokenResult IssueMfaPendingToken(User user);

    /// <summary>
    /// Issues a short-lived, limited-scope JWT used when a user has multiple organisations
    /// and must select one before a full token is issued.
    /// </summary>
    /// <param name="user">The authenticated user.</param>
    /// <param name="authMethod">The authentication method used (e.g. "password", "sso"). Embedded in the token so <c>select-org</c> can log it accurately.</param>
    TokenResult IssueOrgPendingToken(User user, string authMethod = "password");
}

public record TokenResult(string Token, DateTime ExpiresAt);
