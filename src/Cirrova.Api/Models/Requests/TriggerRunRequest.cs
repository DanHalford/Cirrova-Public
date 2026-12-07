using Cirrova.Core.Enums;

namespace Cirrova.Api.Models.Requests;

/// <summary>Request body for POST /api/runs.</summary>
public sealed class TriggerRunRequest
{
    /// <summary>Optional. Target a specific tenancy. Null triggers collection across all enabled tenancies.</summary>
    public Guid? TenancyId { get; init; }

    /// <summary>
    /// Optional. Defaults to <see cref="RunType.Standard"/> (24-hour metrics window).
    /// Use <see cref="RunType.DeepHistory"/> to collect 30 days of hourly metric history.
    /// </summary>
    public RunType? RunType { get; init; }
}
