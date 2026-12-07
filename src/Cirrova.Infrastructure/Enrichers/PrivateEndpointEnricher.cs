using Azure.ResourceManager;
using Azure.ResourceManager.Network;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;
using AzPrivateEndpointResource = Azure.ResourceManager.Network.PrivateEndpointResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.network/privateendpoints</c> ARM resources with the private
/// IP address obtained via the attached network interface.
/// </summary>
public sealed class PrivateEndpointEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.network/privateendpoints";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var peResource = client.GetPrivateEndpointResource(
            AzPrivateEndpointResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var pe = await peResource.GetAsync(cancellationToken: cancellationToken);

        string? privateIp = null;

        var nicId = pe.Value.Data.NetworkInterfaces?.FirstOrDefault()?.Id;
        if (nicId is not null)
        {
            var nic = await client.GetNetworkInterfaceResource(nicId)
                                  .GetAsync(cancellationToken: cancellationToken);
            privateIp = nic.Value.Data.IPConfigurations?.FirstOrDefault()?.PrivateIPAddress;
        }

        return new Cirrova.Core.Models.Resources.PrivateEndpointResource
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
            PrivateIpAddress = privateIp
        };
    }
}
