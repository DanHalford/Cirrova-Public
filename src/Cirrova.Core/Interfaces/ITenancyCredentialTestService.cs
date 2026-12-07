using Cirrova.Core.Enums;

namespace Cirrova.Core.Interfaces;

public interface ITenancyCredentialTestService
{
    Task<TenancyCredentialTestResult> TestAsync(
        string tenantId,
        CredentialType credentialType,
        string? clientId,
        string? clientSecret,
        string? certificateThumbprint,
        CancellationToken cancellationToken = default);
}

public record TenancyCredentialTestResult(bool Success, int SubscriptionCount, string? Error);
