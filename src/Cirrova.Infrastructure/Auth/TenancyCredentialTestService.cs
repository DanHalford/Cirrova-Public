using Azure.Identity;
using Azure.ResourceManager;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Auth;

public sealed class TenancyCredentialTestService : ITenancyCredentialTestService
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    public async Task<TenancyCredentialTestResult> TestAsync(
        string tenantId,
        CredentialType credentialType,
        string? clientId,
        string? clientSecret,
        string? certificateThumbprint,
        CancellationToken cancellationToken = default)
    {
        Azure.Core.TokenCredential credential;

        try
        {
            credential = credentialType switch
            {
                CredentialType.ServicePrincipalSecret =>
                    string.IsNullOrWhiteSpace(clientId)     ? throw new ArgumentException("Client ID is required.")     :
                    string.IsNullOrWhiteSpace(clientSecret) ? throw new ArgumentException("Client secret is required.") :
                    new ClientSecretCredential(tenantId, clientId, clientSecret),

                CredentialType.ManagedIdentity =>
                    new ManagedIdentityCredential(new ManagedIdentityCredentialOptions()),

                CredentialType.ServicePrincipalCertificate =>
                    throw new NotSupportedException("Certificate-based credentials cannot be tested via this endpoint."),

                _ => throw new ArgumentOutOfRangeException(nameof(credentialType))
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new TenancyCredentialTestResult(false, 0, ex.Message);
        }

        using var timeoutCts = new CancellationTokenSource(TestTimeout);
        using var linkedCts  = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        try
        {
            var armClient = new ArmClient(credential);
            var count = 0;

            await foreach (var _ in armClient.GetSubscriptions().GetAllAsync(linkedCts.Token))
                count++;

            if (count == 0)
                return new TenancyCredentialTestResult(false, 0,
                    "Credentials are valid but no subscriptions are visible. " +
                    "Ensure the service principal has at least Reader access on one subscription.");

            return new TenancyCredentialTestResult(true, count, null);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested)
        {
            return new TenancyCredentialTestResult(false, 0,
                "The credential test timed out after 15 seconds. Check that the Tenant ID and credentials are correct.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Surface a clean message; Azure SDK exceptions can be verbose
            var message = ex.Message.Contains('\n')
                ? ex.Message[..ex.Message.IndexOf('\n')].TrimEnd()
                : ex.Message;
            return new TenancyCredentialTestResult(false, 0, message);
        }
    }
}
