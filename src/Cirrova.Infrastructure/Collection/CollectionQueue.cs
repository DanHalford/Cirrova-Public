using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cirrova.Core.Collection;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Collection;

/// <summary>
/// In-process implementation of <see cref="ICollectionQueue"/> backed by an unbounded
/// <see cref="Channel{T}"/>.  Registered as a singleton so the same channel instance
/// is shared between producers (API / scheduler) and the background consumer.
/// </summary>
public sealed class CollectionQueue : ICollectionQueue
{
    private readonly Channel<CollectionRequest> _channel =
        Channel.CreateUnbounded<CollectionRequest>(
            new UnboundedChannelOptions { SingleReader = false });

    /// <inheritdoc />
    public ValueTask EnqueueAsync(CollectionRequest request, CancellationToken cancellationToken = default)
        => _channel.Writer.WriteAsync(request, cancellationToken);

    /// <inheritdoc />
    public async IAsyncEnumerable<CollectionRequest> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(cancellationToken))
        {
            yield return item;
        }
    }
}
