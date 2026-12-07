using System.Runtime.CompilerServices;
using System.Threading.Channels;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// In-process implementation of <see cref="IReportQueue"/> backed by an unbounded
/// <see cref="Channel{T}"/>. Registered as a singleton so the same channel instance
/// is shared between producers (API / scheduler) and the background consumer.
/// </summary>
public sealed class ReportQueue : IReportQueue
{
    private readonly Channel<Guid> _channel =
        Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    /// <inheritdoc />
    public ValueTask EnqueueAsync(Guid reportRunId, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(reportRunId, ct);

    /// <inheritdoc />
    public async IAsyncEnumerable<Guid> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        await foreach (var item in _channel.Reader.ReadAllAsync(ct))
            yield return item;
    }
}
