using Azure.ResourceManager;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Registers <c>microsoft.network/frontdoors</c> resources and populates base fields.
/// </summary>
public sealed class FrontDoorEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.network/frontdoors";

    /// <inheritdoc />
    public Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var b = ResourceBuilder.From(context);

        AzureResourceBase result = new FrontDoorResource
        {
            Id               = b.Id,

            SubscriptionId   = b.SubscriptionId,
            SubscriptionName = b.SubscriptionName,
            ResourceGroup    = b.ResourceGroup,
            ResourceGroupId  = b.ResourceGroupId,
            Name             = b.Name,
            ArmResourceType  = b.ArmResourceType,
            ResourceTypeFriendly = b.ResourceTypeFriendly,
            Location         = b.Location,
            ArmResourceId    = b.ArmResourceId,
            CollectedTags    = b.Tags,
            PricingTier      = null
        };

        return Task.FromResult(result);
    }
}
