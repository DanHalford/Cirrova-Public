using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface IReportRepository
{
    Task<Report?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Report>> GetAllForOrganisationAsync(Guid organisationId, CancellationToken ct = default);
    Task<Report> CreateAsync(Report report, CancellationToken ct = default);
    Task UpdateAsync(Report report, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<ReportRun>> GetRunsForReportAsync(Guid reportId, int take, CancellationToken ct = default);
    Task<ReportRun?> GetRunByIdAsync(Guid runId, CancellationToken ct = default);
    Task<ReportRun> CreateRunAsync(ReportRun run, CancellationToken ct = default);
    Task UpdateRunAsync(ReportRun run, CancellationToken ct = default);

    /// <summary>
    /// Returns all enabled reports that have a schedule defined, each with their most
    /// recent completed run (if any), so the scheduler can determine which are due.
    /// </summary>
    Task<IReadOnlyList<Report>> GetEnabledScheduledReportsAsync(CancellationToken ct = default);

    Task ReassignOwnerAsync(Guid fromUserId, Guid toUserId, CancellationToken ct = default);
}
