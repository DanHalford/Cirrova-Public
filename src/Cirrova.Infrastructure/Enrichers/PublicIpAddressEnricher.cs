using Azure.ResourceManager;
using Azure.ResourceManager.Network;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.network/publicipaddresses</c> ARM resources with the assigned
/// public IP address.
/// </summary>
public sealed class PublicIpAddressEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.network/publicipaddresses";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var pipResource = client.GetPublicIPAddressResource(
            PublicIPAddressResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var pip = await pipResource.GetAsync(cancellationToken: cancellationToken);

        var ipAddress = string.IsNullOrWhiteSpace(pip.Value.Data.IPAddress)
            ? "Not Assigned"
            : pip.Value.Data.IPAddress;

        // A public IP is attached when it has an IPConfiguration reference (linked to a NIC IP
        // config or load balancer frontend) or a NAT gateway association.
        var isAttached = pip.Value.Data.IPConfiguration?.Id is not null
                      || pip.Value.Data.NatGateway?.Id is not null;

        return new PublicIpAddressResource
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
            IpAddress        = ipAddress,
            IsAttached       = isAttached
        };
    }
}
