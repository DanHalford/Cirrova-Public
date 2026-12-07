using Cirrova.Core.Enums;

namespace Cirrova.Api.Models.Requests;

public sealed class CreateTenancyRequest
{
    public required string Name { get; init; }
    public required string AzureTenantId { get; init; }
    public required CredentialType CredentialType { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string? CertificateThumbprint { get; init; }
}
