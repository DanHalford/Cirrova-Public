namespace Cirrova.Core.Models.Reporting;

/// <summary>
/// Serialised as JSON into <c>Report.DefinitionJson</c>. Describes what data the report
/// covers: which subscriptions/resource groups/resource types to include and how many days
/// of cost history to consider.
/// </summary>
public class ReportDefinition
{
    /// <summary>Filter to resources belonging to tenancies with these IDs. Resolved to subscription IDs at execution time.</summary>
    public Guid[]? TenancyIds { get; set; }

    /// <summary>Filter to resources whose subscription matches one of these ARM subscription IDs.</summary>
    public string[]? SubscriptionIds { get; set; }

    /// <summary>Filter to resources whose resource group name matches one of these values (case-insensitive).</summary>
    public string[]? ResourceGroupNames { get; set; }

    /// <summary>Filter to resources whose ARM resource type matches one of these values (e.g. "microsoft.compute/virtualmachines").</summary>
    public string[]? ResourceTypes { get; set; }

    /// <summary>
    /// Number of trailing days of cost data to include when executing the report.
    /// Defaults to 30. Applies to cost-based report types and <c>NewlyDiscoveredResources</c>.
    /// </summary>
    public int DateRangeDays { get; set; } = 30;

    /// <summary>
    /// Tag key to group by for <c>CostByTag</c> reports (e.g. "environment").
    /// Ignored for all other report types.
    /// </summary>
    public string? GroupByTagName { get; set; }

    /// <summary>
    /// Optional tag key/value filters. Resources that do not carry all of the
    /// specified tag key/value pairs (case-insensitive) are excluded from the report.
    /// </summary>
    public Dictionary<string, string>? TagFilters { get; set; }

    /// <summary>
    /// <c>MissingMandatoryTags</c> only. Tag keys that must be present (with a non-blank value).
    /// When null or empty the organisation's mandatory tag policy is used.
    /// </summary>
    public string[]? MandatoryTagKeys { get; set; }

    /// <summary>
    /// <c>ResourcesByTag</c> only. The tag key to list resources for (e.g. "platform").
    /// </summary>
    public string? TagKey { get; set; }

    /// <summary>
    /// <c>ResourcesByTag</c> only. Restricts the report to resources whose <see cref="TagKey"/>
    /// has one of these values (case-insensitive). When null or empty, every resource carrying
    /// the key is listed regardless of value.
    /// </summary>
    public string[]? TagValues { get; set; }
}
