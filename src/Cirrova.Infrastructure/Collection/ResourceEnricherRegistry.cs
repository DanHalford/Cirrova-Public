using Azure.ResourceManager;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// Resolves the correct <see cref="IResourceEnricher"/> for an ARM resource type and
/// invokes it, falling back to a <see cref="GenericAzureResource"/> when no enricher is
/// registered or when the enricher throws.
/// </summary>
public sealed class ResourceEnricherRegistry
{
    private readonly IReadOnlyDictionary<string, IResourceEnricher> _enrichers;

    /// <summary>
    /// Initialises the registry from the set of all registered <see cref="IResourceEnricher"/>
    /// instances (typically injected via DI).
    /// </summary>
    /// <param name="enrichers">All available enrichers.</param>
    public ResourceEnricherRegistry(IEnumerable<IResourceEnricher> enrichers)
    {
        _enrichers = enrichers.ToDictionary(
            e => e.ArmResourceType,
            StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Enriches the resource described by <paramref name="context"/>, returning the most
    /// specific concrete entity type available.  Falls back to <see cref="GenericAzureResource"/>
    /// if no enricher is registered for the ARM type or if the enricher fails.
    /// </summary>
    /// <param name="armClient">The authenticated ARM client.</param>
    /// <param name="context">Resolved base-field context for the resource.</param>
    /// <param name="ct">Cancellation token.</param>
    public async Task<AzureResourceBase> EnrichAsync(
        ArmClient armClient,
        ResourceEnrichmentContext context,
        CancellationToken ct = default)
    {
        if (_enrichers.TryGetValue(context.ArmResourceType, out var enricher))
        {
            try
            {
                return await enricher.EnrichAsync(armClient, context, ct);
            }
            catch
            {
                // Enrichment failure is non-fatal — fall through to generic
            }
        }

        return BuildGeneric(context);
    }

    private static GenericAzureResource BuildGeneric(ResourceEnrichmentContext ctx) => new()
    {
        Id = Guid.NewGuid(),
        SubscriptionId = ctx.SubscriptionId,
        SubscriptionName = ctx.SubscriptionName,
        ResourceGroup = ctx.ResourceGroupName,
        ResourceGroupId = ctx.ResourceGroupId,
        Name = ctx.ResourceName,
        ArmResourceType = ctx.ArmResourceType,
        ResourceTypeFriendly = ctx.ResourceTypeFriendly,
        Location = ctx.Location,
        ArmResourceId = ctx.ArmResourceId,
        CollectedTags = ctx.Tags
    };
}
