using Cirrova.Core.Collection;
using Cirrova.Core.Models.Resources;

namespace Cirrova.Core.Interfaces;

/// <summary>Provides type-specific enrichment for a single ARM resource type.</summary>
public interface IResourceEnricher
{
    /// <summary>The ARM resource type this enricher handles, lowercase, e.g. "microsoft.compute/virtualmachines".</summary>
    string ArmResourceType { get; }

    /// <summary>
    /// Creates the concrete resource entity populated with both the common base fields
    /// (already resolved in <paramref name="context"/>) and any type-specific properties
    /// fetched via <paramref name="armClient"/>.
    /// </summary>
    Task<AzureResourceBase> EnrichAsync(
        object armClient,                    // typed as object here to keep Core free of Azure SDK dependency; cast in implementation
        ResourceEnrichmentContext context,
        CancellationToken cancellationToken = default);
}
