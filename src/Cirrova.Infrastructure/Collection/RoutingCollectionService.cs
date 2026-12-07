using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Demo;

namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// Inspects the requesting organisation and routes to <see cref="DemoCollectionService"/>
/// for demo orgs, or to <see cref="AzureCollectionService"/> for real ones.
/// </summary>
public sealed class RoutingCollectionService(
    AzureCollectionService azureService,
    DemoCollectionService demoService,
    IOrganisationRepository organisationRepository) : ICollectionService
{
    public async Task ExecuteAsync(CollectionRequest request, CancellationToken cancellationToken = default)
    {
        if (request.OrganisationId.HasValue)
        {
            var org = await organisationRepository.GetByIdAsync(request.OrganisationId.Value, cancellationToken);
            if (org?.IsDemo == true)
            {
                await demoService.ExecuteAsync(request, cancellationToken);
                return;
            }
        }

        await azureService.ExecuteAsync(request, cancellationToken);
    }
}
