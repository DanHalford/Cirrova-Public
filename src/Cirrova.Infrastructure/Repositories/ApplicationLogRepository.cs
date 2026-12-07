using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

/// <inheritdoc />
public class ApplicationLogRepository(CirrovaDbContext dbContext) : IApplicationLogRepository
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ApplicationLogEntry>> QueryAsync(ApplicationLogQuery query, CancellationToken ct = default)
    {
        var q = dbContext.ApplicationLogs.AsNoTracking()
            .Where(l => l.Timestamp >= query.From && l.Timestamp <= query.To);

        if (query.OrganisationId.HasValue)
            q = q.Where(l => l.OrganisationId == query.OrganisationId);

        if (query.SystemOnly)
            q = q.Where(l => l.OrganisationId == null);

        if (!string.IsNullOrWhiteSpace(query.Level))
            q = q.Where(l => l.Level == query.Level);

        if (!string.IsNullOrWhiteSpace(query.EventType))
            q = q.Where(l => l.EventType == query.EventType);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var pattern = LikePattern.Contains(query.Search.Trim());
            q = q.Where(l => EF.Functions.ILike(l.RenderedMessage, pattern));
        }

        return await q
            .OrderByDescending(l => l.Timestamp)
            .Take(Math.Clamp(query.Take, 1, 500))
            .ToListAsync(ct);
    }
}
