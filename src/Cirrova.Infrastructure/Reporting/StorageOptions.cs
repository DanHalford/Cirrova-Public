using Microsoft.Extensions.Configuration;

namespace Cirrova.Infrastructure.Reporting;

/// <summary>
/// Where report result files are kept, read from <c>Cirrova:Storage</c>. Files go to
/// <see cref="LocalPath"/> on disk unless <see cref="ConnectionString"/> is set, in which case
/// they go to an Azure Blob Storage container.
/// </summary>
public class StorageOptions
{
    public const string SectionName = "Cirrova:Storage";

    /// <summary>Folder for report files. Relative paths are resolved against the app's base directory. Default <c>data/reports</c>.</summary>
    public string LocalPath { get; init; } = Path.Combine("data", "reports");

    /// <summary>Optional Azure Storage connection string. When set, reports are stored in Blob Storage.</summary>
    public string? ConnectionString { get; init; }

    /// <summary>Blob container name, used with <see cref="ConnectionString"/>. Default <c>cirrova-reports</c>.</summary>
    public string ContainerName { get; init; } = "cirrova-reports";

    public bool UseBlobStorage => !string.IsNullOrWhiteSpace(ConnectionString);

    /// <summary>The absolute folder for local report files.</summary>
    public string ResolvedLocalPath => Path.GetFullPath(LocalPath, AppContext.BaseDirectory);

    public static StorageOptions FromConfiguration(IConfiguration configuration) =>
        configuration.GetSection(SectionName).Get<StorageOptions>() ?? new StorageOptions();
}
