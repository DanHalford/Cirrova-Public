using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

/// <summary>
/// EF Core implementation of <see cref="IReportRepository"/>.
/// </summary>
public class ReportRepository(CirrovaDbContext dbContext) : IReportRepository
{
    /// <inheritdoc />
    public async Task<Report?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await dbContext.Reports
            .Include(r => r.CreatedBy)
            .FirstOrDefaultAsync(r => r.Id == id, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Report>> GetAllForOrganisationAsync(
        Guid organisationId, CancellationToken ct = default) =>
        await dbContext.Reports
            .Where(r => r.OrganisationId == organisationId)
            .Include(r => r.CreatedBy)
            .Include(r => r.Runs
                .OrderByDescending(run => run.QueuedAt)
                .Take(1))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<Report> CreateAsync(Report report, CancellationToken ct = default)
    {
        report.CreatedAt = DateTime.UtcNow;
        dbContext.Reports.Add(report);
        await dbContext.SaveChangesAsync(ct);
        return report;
    }

    /// <inheritdoc />
    public async Task UpdateAsync(Report report, CancellationToken ct = default)
    {
        report.UpdatedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var report = await dbContext.Reports.FindAsync([id], ct)
            ?? throw new KeyNotFoundException($"Report {id} not found.");

        // ReportRuns cascade automatically via DeleteBehavior.Cascade.
        dbContext.Reports.Remove(report);
        await dbContext.SaveChangesAsync(ct);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ReportRun>> GetRunsForReportAsync(
        Guid reportId, int take, CancellationToken ct = default) =>
        await dbContext.ReportRuns
            .Where(r => r.ReportId == reportId)
            .OrderByDescending(r => r.QueuedAt)
            .Take(take)
            .ToListAsync(ct);

    /// <inheritdoc />
    public async Task<ReportRun?> GetRunByIdAsync(Guid runId, CancellationToken ct = default) =>
        await dbContext.ReportRuns
            .Include(r => r.Report)
            .FirstOrDefaultAsync(r => r.Id == runId, ct);

    /// <inheritdoc />
    public async Task<ReportRun> CreateRunAsync(ReportRun run, CancellationToken ct = default)
    {
        dbContext.ReportRuns.Add(run);
        await dbContext.SaveChangesAsync(ct);
        return run;
    }

    /// <inheritdoc />
    public async Task UpdateRunAsync(ReportRun run, CancellationToken ct = default) =>
        await dbContext.SaveChangesAsync(ct);

    /// <inheritdoc />
    public async Task ReassignOwnerAsync(Guid fromUserId, Guid toUserId, CancellationToken ct = default) =>
        await dbContext.Reports
            .Where(r => r.CreatedByUserId == fromUserId)
            .ExecuteUpdateAsync(
                s => s.SetProperty(r => r.CreatedByUserId, toUserId),
                ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<Report>> GetEnabledScheduledReportsAsync(
        CancellationToken ct = default) =>
        await dbContext.Reports
            .Where(r => r.IsEnabled && r.ScheduleJson != null)
            .Include(r => r.Runs
                .Where(run => run.Status == Cirrova.Core.Enums.ReportStatus.Completed)
                .OrderByDescending(run => run.CompletedAt)
                .Take(1))
            .ToListAsync(ct);
}
