using Azure.ResourceManager;
using Azure.ResourceManager.Compute;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;
using AzSnapshotResource = Azure.ResourceManager.Compute.SnapshotResource;

namespace Cirrova.Infrastructure.Enrichers;

/// <summary>
/// Enriches <c>microsoft.compute/snapshots</c> ARM resources with size, age,
/// source disk reference, and whether the snapshot is incremental.
/// </summary>
public sealed class DiskSnapshotEnricher : IResourceEnricher
{
    /// <inheritdoc />
    public string ArmResourceType => "microsoft.compute/snapshots";

    /// <inheritdoc />
    public async Task<AzureResourceBase> EnrichAsync(
        object armClient,
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default)
    {
        var client = (ArmClient)armClient;
        var b = ResourceBuilder.From(context);

        var snapshotResource = client.GetSnapshotResource(
            AzSnapshotResource.CreateResourceIdentifier(
                context.SubscriptionId,
                context.ResourceGroupName,
                context.ResourceName));

        var snapshot = await snapshotResource.GetAsync(cancellationToken: cancellationToken);

        return new DiskSnapshotResource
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
            SizeGb           = snapshot.Value.Data.DiskSizeGB,
            StorageType      = snapshot.Value.Data.Sku?.Name?.ToString(),
            CreatedAt        = snapshot.Value.Data.TimeCreated?.UtcDateTime,
            SourceDiskArmId  = snapshot.Value.Data.CreationData?.SourceResourceId?.ToString(),
            IsIncremental    = snapshot.Value.Data.Incremental,
        };
    }
}
