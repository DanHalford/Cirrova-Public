using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;
using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Repositories;

public class FavouriteRepository(CirrovaDbContext db) : IFavouriteRepository
{
    public async Task<IReadOnlyList<UserFavourite>> GetForUserAsync(Guid userId, Guid organisationId, CancellationToken ct = default)
        => await db.UserFavourites
            .Where(f => f.UserId == userId && f.OrganisationId == organisationId)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync(ct);

    public async Task<UserFavourite?> GetByKeyAsync(Guid userId, Guid organisationId, FavouriteType type, string itemKey, CancellationToken ct = default)
        => await db.UserFavourites
            .FirstOrDefaultAsync(f => f.UserId == userId && f.OrganisationId == organisationId && f.Type == type && f.ItemKey == itemKey, ct);

    public async Task<UserFavourite> AddAsync(UserFavourite favourite, CancellationToken ct = default)
    {
        db.UserFavourites.Add(favourite);
        await db.SaveChangesAsync(ct);
        return favourite;
    }

    public async Task RemoveAsync(Guid id, Guid userId, CancellationToken ct = default)
    {
        var favourite = await db.UserFavourites
            .FirstOrDefaultAsync(f => f.Id == id && f.UserId == userId, ct);

        if (favourite is not null)
        {
            db.UserFavourites.Remove(favourite);
            await db.SaveChangesAsync(ct);
        }
    }
}
