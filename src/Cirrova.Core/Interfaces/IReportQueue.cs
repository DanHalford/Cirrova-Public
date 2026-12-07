namespace Cirrova.Core.Interfaces;

/// <summary>
/// In-process queue that carries <see cref="ReportRun"/> IDs from producers
/// (API endpoints / scheduled service) to the <c>ReportBackgroundService</c> consumer.
/// </summary>
public interface IReportQueue
{
    ValueTask EnqueueAsync(Guid reportRunId, CancellationToken ct = default);
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct = default);
}
