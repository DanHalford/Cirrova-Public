using Azure.Storage.Blobs;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Azure Blob Storage implementation of <see cref="IReportStorageService"/>, used when
/// <c>Cirrova:Storage:ConnectionString</c> is set. Files are streamed through the app on
/// download, so the container can stay private.
/// </summary>
public class BlobReportStorageService : IReportStorageService
{
    private readonly BlobContainerClient _container;

    public BlobReportStorageService(StorageOptions options)
    {
        var serviceClient = new BlobServiceClient(options.ConnectionString);
        _container = serviceClient.GetBlobContainerClient(options.ContainerName);
    }

    /// <inheritdoc />
    public async Task<string> UploadAsync(
        Guid organisationId,
        Guid reportId,
        Guid runId,
        Stream content,
        CancellationToken ct = default)
    {
        var blobPath = ReportFilePath.For(organisationId, reportId, runId);
        await _container.CreateIfNotExistsAsync(cancellationToken: ct);
        await _container.GetBlobClient(blobPath).UploadAsync(content, overwrite: true, cancellationToken: ct);
        return blobPath;
    }

    /// <inheritdoc />
    public async Task<Stream> OpenReadAsync(string path, CancellationToken ct = default) =>
        await _container.GetBlobClient(path).OpenReadAsync(cancellationToken: ct);

    /// <inheritdoc />
    public async Task<string> ReadAsync(string path, CancellationToken ct = default)
    {
        var response = await _container.GetBlobClient(path).DownloadContentAsync(ct);
        using var stream = response.Value.Content.ToStream();
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string path, CancellationToken ct = default) =>
        await _container.GetBlobClient(path).DeleteIfExistsAsync(cancellationToken: ct);
}
