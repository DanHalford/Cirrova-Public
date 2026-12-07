using Cirrova.Core.Collection;

namespace Cirrova.Core.Interfaces;

public interface ICollectionService
{
    Task ExecuteAsync(CollectionRequest request, CancellationToken cancellationToken = default);
}
