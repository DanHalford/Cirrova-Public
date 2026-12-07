namespace Cirrova.Core.Models.Resources;

public class DiskSnapshotResource : AzureResourceBase
{
    public int? SizeGb { get; init; }
    public string? StorageType { get; init; }
    public DateTime? CreatedAt { get; init; }

    /// <summary>ARM resource ID of the source managed disk (if available).</summary>
    public string? SourceDiskArmId { get; init; }

    /// <summary>True if this is an incremental snapshot rather than a full snapshot.</summary>
    public bool? IsIncremental { get; init; }
}
