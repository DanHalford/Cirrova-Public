using Cirrova.Core.Interfaces;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Stores report files on local disk under <see cref="StorageOptions.LocalPath"/> (the default).
/// In a container, mount a volume there so files survive redeployment; with several instances,
/// use shared storage or Blob Storage instead.
/// </summary>
public class LocalReportStorageService(StorageOptions options) : IReportStorageService
{
    private readonly string _root = options.ResolvedLocalPath;

    /// <inheritdoc />
    public async Task<string> UploadAsync(
        Guid organisationId,
        Guid reportId,
        Guid runId,
        Stream content,
        CancellationToken ct = default)
    {
        var path = ReportFilePath.For(organisationId, reportId, runId);
        var fullPath = Resolve(path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // Write to a temporary file and move it into place, so a reader never sees a partial file.
        var tempPath = fullPath + ".tmp";
        await using (var file = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(file, ct);
        }
        File.Move(tempPath, fullPath, overwrite: true);
        return path;
    }

    /// <inheritdoc />
    public Task<Stream> OpenReadAsync(string path, CancellationToken ct = default) =>
        Task.FromResult<Stream>(new FileStream(Resolve(path), FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true));

    /// <inheritdoc />
    public Task<string> ReadAsync(string path, CancellationToken ct = default) =>
        File.ReadAllTextAsync(Resolve(path), System.Text.Encoding.UTF8, ct);

    /// <inheritdoc />
    public Task DeleteAsync(string path, CancellationToken ct = default)
    {
        var fullPath = Resolve(path);
        if (File.Exists(fullPath))
            File.Delete(fullPath);
        return Task.CompletedTask;
    }

    /// <summary>Maps a stored path to a file under the root, refusing anything that escapes it.</summary>
    private string Resolve(string path)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, path));
        var rootWithSeparator = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal))
            throw new ArgumentException("Report file path is outside the storage folder.", nameof(path));
        return fullPath;
    }
}
