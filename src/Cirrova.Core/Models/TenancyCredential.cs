using Cirrova.Core.Enums;

namespace Cirrova.Core.Models;

public class TenancyCredential
{
    public Guid Id { get; init; }
    public Guid TenancyId { get; init; }
    public AzureTenancy Tenancy { get; init; } = null!;
    public CredentialType CredentialType { get; init; }
    public string? ClientId { get; init; }
    public string? EncryptedSecret { get; init; }
    public string? CertificateThumbprint { get; init; }
    public bool IsActive { get; init; } = true;
    public DateTime CreatedAt { get; init; }
}
