namespace Cirrova.Core.Models.Resources;

public class RecoveryServicesVaultResource : AzureResourceBase
{
    /// <summary>SKU name (e.g. "Standard", "RS0").</summary>
    public string? SkuName { get; init; }
}
