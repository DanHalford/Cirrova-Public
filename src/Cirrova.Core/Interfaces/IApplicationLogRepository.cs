using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

/// <summary>Reads the application log written by the Serilog PostgreSQL sink.</summary>
public interface IApplicationLogRepository
{
    /// <summary>Returns matching entries, newest first.</summary>
    Task<IReadOnlyList<ApplicationLogEntry>> QueryAsync(ApplicationLogQuery query, CancellationToken ct = default);
}
