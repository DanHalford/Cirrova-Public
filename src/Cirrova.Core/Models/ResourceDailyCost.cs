namespace Cirrova.Core.Models;

/// <summary>
/// Records the actual cost charged for an Azure resource on a single calendar day,
/// as reported by the Azure Cost Management API during a collection run.
/// One row per (NormalisedResourceId, Date) — rows are upserted, not duplicated across runs.
/// </summary>
public class ResourceDailyCost
{
    /// <summary>
    /// Normalised (lower-case, trailing-slash-trimmed) ARM resource ID.
    /// Matches the key used in the resource tables so UI queries can join without a FK.
    /// Part of the composite primary key.
    /// </summary>
    public string ResourceArmId { get; set; } = string.Empty;

    /// <summary>The calendar day this cost covers. Part of the composite primary key.</summary>
    public DateOnly Date { get; set; }

    /// <summary>Cost charged on this day in <see cref="Currency"/>.</summary>
    public decimal Cost { get; set; }

    public string Currency { get; set; } = string.Empty;

    /// <summary>The most recent run that wrote or updated this cost row.</summary>
    public Guid? LastUpdatedByRunId { get; set; }
}
