using Cirrova.Core.Enums;
using Cirrova.Core.Models;

namespace Cirrova.Core.Interfaces;

public interface ITenancyEventRepository
{
    /// <summary>
    /// Returns all events for a tenancy, optionally filtered by date range and category.
    /// Results are ordered by OccurredAt descending.
    /// </summary>
    Task<IReadOnlyList<TenancyEvent>> GetByTenancyAsync(
        Guid tenancyId,
        DateTime? from = null,
        DateTime? to = null,
        EventCategory? category = null,
        CancellationToken ct = default);

    /// <summary>
    /// Returns events across multiple tenancies, optionally filtered by date range and category.
    /// Results are ordered by OccurredAt descending.
    /// </summary>
    Task<IReadOnlyList<TenancyEvent>> GetForTenanciesAsync(
        IReadOnlyList<Guid> tenancyIds,
        DateTime? from = null,
        DateTime? to = null,
        EventCategory? category = null,
        CancellationToken ct = default);

    Task<TenancyEvent?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<TenancyEvent> CreateAsync(TenancyEvent tenancyEvent, CancellationToken ct = default);

    Task<bool> UpdateAsync(TenancyEvent tenancyEvent, CancellationToken ct = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
