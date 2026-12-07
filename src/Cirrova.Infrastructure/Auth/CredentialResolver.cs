using System.Security.Cryptography;
using Azure.Identity;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Cirrova.Infrastructure.Auth;

/// <summary>
/// Resolves an Azure <c>TokenCredential</c> from a stored <see cref="TenancyCredential"/>
/// configuration record.
/// </summary>
/// <remarks>
/// The return type is <see langword="object"/> to keep <c>Cirrova.Core</c> free of a
/// direct Azure SDK dependency.  Callers in the Infrastructure layer cast the result to
/// <c>Azure.Core.TokenCredential</c>.
/// </remarks>
public sealed class CredentialResolver : ICredentialResolver
{
    /// <summary>
    /// The data protection purpose string used when protecting and unprotecting client
    /// secrets. Must match the purpose used in <c>TenancyEndpoints</c> when the secret
    /// is first encrypted.
    /// </summary>
    public const string ProtectorPurpose = "Cirrova.TenancyCredential.ClientSecret";

    private readonly IDataProtector _protector;

    public CredentialResolver(IDataProtectionProvider dataProtectionProvider)
    {
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// Thrown when required credential fields (<see cref="TenancyCredential.ClientId"/> or
    /// <see cref="TenancyCredential.EncryptedSecret"/>) are missing for the selected
    /// credential type.
    /// </exception>
    /// <exception cref="NotImplementedException">
    /// Thrown when certificate-based authentication is requested (not yet implemented).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Thrown for an unrecognised <see cref="CredentialType"/> value.
    /// </exception>
    public object Resolve(TenancyCredential credential) => credential.CredentialType switch
    {
        CredentialType.ServicePrincipalSecret =>
            new ClientSecretCredential(
                tenantId:     credential.Tenancy.AzureTenantId,
                clientId:     credential.ClientId
                              ?? throw new InvalidOperationException(
                                  $"ClientId is required for ServicePrincipalSecret credential (TenancyCredential {credential.Id})."),
                clientSecret: UnprotectSecret(
                                  credential.EncryptedSecret
                                  ?? throw new InvalidOperationException(
                                      $"EncryptedSecret is required for ServicePrincipalSecret credential (TenancyCredential {credential.Id})."),
                                  credential.Id)),

        CredentialType.ServicePrincipalCertificate =>
            throw new NotImplementedException(
                "Certificate-based service principal credentials are not yet implemented."),

        CredentialType.ManagedIdentity =>
            new ManagedIdentityCredential(new ManagedIdentityCredentialOptions()),

        _ => throw new ArgumentOutOfRangeException(
                 nameof(credential.CredentialType),
                 credential.CredentialType,
                 "Unknown credential type.")
    };

    private string UnprotectSecret(string encryptedSecret, Guid credentialId)
    {
        try
        {
            return _protector.Unprotect(encryptedSecret);
        }
        catch (CryptographicException ex)
        {
            throw new InvalidOperationException(
                $"Failed to decrypt the client secret for TenancyCredential {credentialId}. " +
                "The credential may have been created before encryption was enabled, or with a " +
                "different data-protection key. Re-save the credential via PUT /api/tenancies/{{id}} " +
                "to replace it with a freshly encrypted value.",
                ex);
        }
    }
}
