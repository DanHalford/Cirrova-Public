using Cirrova.Core.Models.Alerting;

namespace Cirrova.Core.Interfaces;

public interface IAlertChannelRepository
{
    Task<IReadOnlyList<AlertChannel>> GetByOrganisationAsync(Guid organisationId, CancellationToken ct = default);
    Task<AlertChannel?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<AlertChannel> CreateAsync(AlertChannel channel, CancellationToken ct = default);
    Task<bool> UpdateAsync(AlertChannel channel, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}
