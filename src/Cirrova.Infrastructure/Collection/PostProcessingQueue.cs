using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// In-process implementation of <see cref="IPostProcessingQueue"/> backed by an unbounded
/// <see cref="Channel{T}"/>. Registered as a singleton so the same channel instance is shared
/// between the collection worker (producer) and the post-processing worker (consumer).
/// </summary>
public sealed class PostProcessingQueue : IPostProcessingQueue
{
    private readonly Channel<PostProcessingRequest> _channel =
        Channel.CreateUnbounded<PostProcessingRequest>(
            new UnboundedChannelOptions { SingleReader = false });

    /// <inheritdoc />
    public ValueTask EnqueueAsync(PostProcessingRequest request, CancellationToken cancellationToken = default)
        => _channel.Writer.WriteAsync(request, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<PostProcessingRequest> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            yield return item;
        }
    }
}
