namespace Cirrova.Core.Models.Resources;

public class BackupVaultResource : AzureResourceBase
{
    /// <summary>
    /// Storage redundancy type of the vault store
    /// (e.g. "LocallyRedundant", "ZoneRedundant", "GeoRedundant").
    /// </summary>
    public string? StorageRedundancy { get; init; }
}
