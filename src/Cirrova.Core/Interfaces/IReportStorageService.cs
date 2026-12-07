namespace Cirrova.Core.Interfaces;

/// <summary>
/// Stores report result files (CSV). Paths are relative and storage-neutral:
/// <c>{organisationId}/{reportId}/{runId}.csv</c>.
/// </summary>
public interface IReportStorageService
{
    /// <summary>Stores the CSV stream and returns its path.</summary>
    Task<string> UploadAsync(
        Guid organisationId,
        Guid reportId,
        Guid runId,
        Stream content,
        CancellationToken ct = default);

    /// <summary>Opens the file at the given path for reading. The caller disposes the stream.</summary>
    Task<Stream> OpenReadAsync(string path, CancellationToken ct = default);

    /// <summary>Reads the file at the given path and returns it as a string.</summary>
    Task<string> ReadAsync(string path, CancellationToken ct = default);

    /// <summary>Deletes the file at the given path, if it exists.</summary>
    Task DeleteAsync(string path, CancellationToken ct = default);
}
