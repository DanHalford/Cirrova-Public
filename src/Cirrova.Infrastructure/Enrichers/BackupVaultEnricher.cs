using Azure.ResourceManager;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.dataprotection/backupvaults</c> ARM resources.
/// Records the resource in its own typed table.  Storage redundancy details require
/// the Azure DataProtection ARM SDK which is not yet available as a stable NuGet package;
/// that field is persisted as null until the SDK is released.
/// </summary>
public sealed class BackupVaultEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.dataprotection/backupvaults";

    /// <inheritdoc />
    public Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var b = ResourceBuilder.From(context);

        return Task.FromResult<AzureResourceBase>(new BackupVaultResource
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
            StorageRedundancy = null,
        });
    }
}
