using Azure.Storage.Blobs;
using Azure.Storage.Sas;
using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Azure Blob Storage implementation of <see cref="IReportStorageService"/>.
/// Authenticates via the storage account connection string, which is stored in Key Vault
/// as <c>Cirrova--Storage--ConnectionString</c>. Using a connection string (shared key)
/// allows SAS tokens to be generated directly without requiring the
/// <c>Storage Blob Delegator</c> role.
/// </summary>
public class ReportStorageService : IReportStorageService
{
    private readonly BlobContainerClient _container;

    public ReportStorageService(StorageOptions options)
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
        var blobPath = $"{organisationId}/{reportId}/{runId}.csv";
        var blobClient = _container.GetBlobClient(blobPath);
        await blobClient.UploadAsync(content, overwrite: true, cancellationToken: ct);
        return blobPath;
    }

    /// <inheritdoc />
    public Task<Uri> GenerateDownloadUriAsync(string blobPath, string? fileName = null, CancellationToken ct = default)
    {
        var blobClient = _container.GetBlobClient(blobPath);

        var sasBuilder = new BlobSasBuilder
        {
            BlobContainerName = _container.Name,
            BlobName          = blobPath,
            Resource          = "b",
            StartsOn          = DateTimeOffset.UtcNow.AddMinutes(-5), // clock-skew buffer
            ExpiresOn         = DateTimeOffset.UtcNow.AddHours(1),
        };

        if (!string.IsNullOrWhiteSpace(fileName))
            sasBuilder.ContentDisposition = $"attachment; filename=\"{fileName}\"";

        sasBuilder.SetPermissions(BlobSasPermissions.Read);

        // GenerateSasUri works synchronously when the client was created with a
        // connection string (shared key credential) — no network call required.
        return Task.FromResult(blobClient.GenerateSasUri(sasBuilder));
    }

    /// <inheritdoc />
    public async Task<string> ReadAsync(string blobPath, CancellationToken ct = default)
    {
        var blobClient = _container.GetBlobClient(blobPath);
        var response = await blobClient.DownloadContentAsync(ct);
        using var stream = response.Value.Content.ToStream();
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string blobPath, CancellationToken ct = default)
    {
        var blobClient = _container.GetBlobClient(blobPath);
        await blobClient.DeleteIfExistsAsync(cancellationToken: ct);
    }
}
