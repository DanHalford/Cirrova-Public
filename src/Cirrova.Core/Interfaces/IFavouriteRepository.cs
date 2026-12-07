using Cirrova.Core.Models.Identity;

namespace Cirrova.Core.Interfaces;

public interface IFavouriteRepository
{
    Task<IReadOnlyList<UserFavourite>> GetForUserAsync(Guid userId, Guid organisationId, CancellationToken ct = default);

    Task<UserFavourite?> GetByKeyAsync(Guid userId, Guid organisationId, FavouriteType type, string itemKey, CancellationToken ct = default);

    Task<UserFavourite> AddAsync(UserFavourite favourite, CancellationToken ct = default);

    /// <summary>Removes the favourite with the given ID, scoped to userId to prevent cross-user deletion.</summary>
    Task RemoveAsync(Guid id, Guid userId, CancellationToken ct = default);
}
