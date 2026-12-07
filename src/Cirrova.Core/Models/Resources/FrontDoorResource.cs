namespace Cirrova.Core.Models.Resources;

/// <summary>
/// Classic Front Door. Azure.ResourceManager.Network enricher not yet implemented;
/// populated via GenericAzureResource path.
/// </summary>
public class FrontDoorResource : AzureResourceBase
{
    public string? PricingTier { get; init; }
}
