namespace Cirrova.Core.Interfaces;

/// <summary>
/// Abstracts Azure Blob Storage operations for report CSV files.
/// </summary>
public interface IReportStorageService
{
    /// <summary>
    /// Uploads the CSV stream and returns the blob path
    /// (<c>{organisationId}/{reportId}/{runId}.csv</c>).
    /// </summary>
    Task<string> UploadAsync(
        Guid organisationId,
        Guid reportId,
        Guid runId,
        Stream content,
        CancellationToken ct = default);

    /// <summary>
    /// Generates a short-lived (1 hour) SAS download URI for the given blob path.
    /// When <paramref name="fileName"/> is provided it is embedded in the SAS token as a
    /// <c>Content-Disposition: attachment</c> override so the browser uses that name.
    /// </summary>
    Task<Uri> GenerateDownloadUriAsync(string blobPath, string? fileName = null, CancellationToken ct = default);

    /// <summary>Reads the blob content at the given path and returns it as a string.</summary>
    Task<string> ReadAsync(string blobPath, CancellationToken ct = default);

    /// <summary>Deletes the blob at the given path, if it exists.</summary>
    Task DeleteAsync(string blobPath, CancellationToken ct = default);
}
