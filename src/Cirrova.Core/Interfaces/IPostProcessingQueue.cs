using Cirrova.Core.Collection;

namespace Cirrova.Core.Interfaces;

public interface IPostProcessingQueue
{
    ValueTask EnqueueAsync(PostProcessingRequest request, CancellationToken cancellationToken = default);
    IAsyncEnumerable<PostProcessingRequest> ReadAllAsync(CancellationToken cancellationToken = default);
}
