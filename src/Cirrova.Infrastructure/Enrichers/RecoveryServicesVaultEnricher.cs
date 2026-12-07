using Azure.ResourceManager;
using Azure.ResourceManager.RecoveryServices;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;
using AzRecoveryServicesVaultResource = Azure.ResourceManager.RecoveryServices.RecoveryServicesVaultResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.recoveryservices/vaults</c> ARM resources with SKU tier.
/// </summary>
public sealed class RecoveryServicesVaultEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.recoveryservices/vaults";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var vaultResource = client.GetRecoveryServicesVaultResource(
            AzRecoveryServicesVaultResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var vault = await vaultResource.GetAsync(cancellationToken: cancellationToken);

        return new Cirrova.Core.Models.Resources.RecoveryServicesVaultResource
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
            SkuName          = vault.Value.Data.Sku?.Name.ToString(),
        };
    }
}
