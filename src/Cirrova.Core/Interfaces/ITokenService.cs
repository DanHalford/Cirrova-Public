using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface ITokenService
{
    TokenResult IssueToken(User user, Organisation organisation, bool isOwner);

    /// <summary>
    /// Issues a short-lived, limited-scope JWT used exclusively for the MFA verification step.
    /// The token contains the user ID but no organisation claims, and expires in 5 minutes.
    /// </summary>
    TokenResult IssueMfaPendingToken(User user);
}

public record TokenResult(string Token, DateTime ExpiresAt);
