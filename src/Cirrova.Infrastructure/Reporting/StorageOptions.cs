namespace Cirrova.Infrastructure.Reporting;

public class StorageOptions
{
    public const string SectionName = "Cirrova:Storage";

    /// <summary>Full Azure Storage connection string — stored in Key Vault as <c>Cirrova--Storage--ConnectionString</c>.</summary>
    public required string ConnectionString { get; init; }

    /// <summary>Blob container name (e.g. "cirrova-reports").</summary>
    public required string ContainerName { get; init; }
}
