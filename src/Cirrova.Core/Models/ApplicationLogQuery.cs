namespace Cirrova.Core.Models;

/// <summary>Filter for <see cref="Interfaces.IApplicationLogRepository.QueryAsync"/>.</summary>
public sealed record ApplicationLogQuery
{
    public required DateTime From { get; init; }
    public required DateTime To { get; init; }
    public Guid? OrganisationId { get; init; }

    /// <summary>Only events with no organisation (written by background services).</summary>
    public bool SystemOnly { get; init; }

    public string? Level { get; init; }
    public string? EventType { get; init; }

    /// <summary>Case-insensitive substring of the rendered message.</summary>
    public string? Search { get; init; }

    public int Take { get; init; } = 100;
}
