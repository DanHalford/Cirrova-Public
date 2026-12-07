using Cirrova.Core.Collection;

namespace Cirrova.Core.Interfaces;

public interface ICollectionQueue
{
    ValueTask EnqueueAsync(CollectionRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<CollectionRequest> ReadAllAsync(CancellationToken cancellationToken = default);
}
