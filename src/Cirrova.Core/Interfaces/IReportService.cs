namespace Cirrova.Core.Interfaces;

/// <summary>
/// Scoped service that executes a single report run end-to-end: querying data, generating
/// a CSV, uploading it to blob storage, updating the run status, and sending notifications.
/// </summary>
public interface IReportService
{
    Task ExecuteAsync(Guid reportRunId, CancellationToken ct = default);
}
