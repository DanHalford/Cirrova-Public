namespace Cirrova.Core.Models.Resources;

public class LogAnalyticsWorkspaceResource : AzureResourceBase
{
    public string? SkuName { get; init; }

    /// <summary>Data retention period in days.</summary>
    public int? RetentionDays { get; init; }
}
