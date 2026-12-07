using Cirrova.Core.Interfaces;
using Cirrova.Core.Models.Identity;

namespace Cirrova.Api.Endpoints;

public static class FavouriteEndpoints
{
    public static IEndpointRouteBuilder MapFavouriteEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/favourites")
            .WithTags("Favourites")
            .RequireAuthorization();

        // GET /api/favourites
        group.MapGet("/", async (
            ICurrentUser currentUser,
            IFavouriteRepository repo,
            IResourceRepository resourceRepo,
            CancellationToken ct) =>
        {
            var favourites = await repo.GetForUserAsync(currentUser.UserId, currentUser.OrganisationId, ct);

            // Resolve ARM IDs → DB GUIDs for Resource-type favourites in one batch query
            var resourceArmIds = favourites
                .Where(f => f.Type == FavouriteType.Resource)
                .Select(f => f.ItemKey)
                .ToList();

            var armToDbId = resourceArmIds.Count > 0
                ? await resourceRepo.GetIdsByArmIdsAsync(resourceArmIds, ct)
                : new Dictionary<string, Guid>();

            return Results.Ok(favourites.Select(f => new
            {
                id          = f.Id,
                type        = f.Type.ToString(),
                itemKey     = f.ItemKey,
                resourceId  = f.Type == FavouriteType.Resource && armToDbId.TryGetValue(f.ItemKey, out var dbId)
                                ? (Guid?)dbId
                                : null,
                displayName = f.DisplayName,
                createdAt   = f.CreatedAt
            }));
        })
        .WithName("GetFavourites")
        .WithSummary("List all favourites for the current user");

        // GET /api/favourites/check?type=Resource&itemKey=...
        group.MapGet("/check", async (
            ICurrentUser currentUser,
            IFavouriteRepository repo,
            CancellationToken ct,
            string? type = null,
            string? itemKey = null) =>
        {
            if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(itemKey))
                return Results.BadRequest(new { error = "type and itemKey are required." });

            if (!Enum.TryParse<FavouriteType>(type, ignoreCase: true, out var favouriteType))
                return Results.BadRequest(new { error = $"Unknown favourite type: {type}" });

            var favourite = await repo.GetByKeyAsync(currentUser.UserId, currentUser.OrganisationId, favouriteType, itemKey, ct);
            return Results.Ok(new
            {
                isFavourited = favourite is not null,
                id           = favourite?.Id
            });
        })
        .WithName("CheckFavourite")
        .WithSummary("Check whether a specific item is favourited by the current user");

        // POST /api/favourites
        group.MapPost("/", async (
            AddFavouriteRequest body,
            ICurrentUser currentUser,
            IFavouriteRepository repo,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.ItemKey))
                return Results.BadRequest(new { error = "itemKey is required." });

            if (!Enum.TryParse<FavouriteType>(body.Type, ignoreCase: true, out var favouriteType))
                return Results.BadRequest(new { error = $"Unknown favourite type: {body.Type}" });

            // Idempotent: return existing if already favourited
            var existing = await repo.GetByKeyAsync(currentUser.UserId, currentUser.OrganisationId, favouriteType, body.ItemKey, ct);
            if (existing is not null)
                return Results.Ok(new { id = existing.Id, alreadyExists = true });

            var favourite = new UserFavourite
            {
                Id             = Guid.NewGuid(),
                UserId         = currentUser.UserId,
                OrganisationId = currentUser.OrganisationId,
                Type           = favouriteType,
                ItemKey        = body.ItemKey,
                DisplayName    = body.DisplayName?.Trim(),
                CreatedAt      = DateTime.UtcNow
            };

            await repo.AddAsync(favourite, ct);
            return Results.Created($"/api/favourites/{favourite.Id}", new { id = favourite.Id });
        })
        .WithName("AddFavourite")
        .WithSummary("Add an item to the current user's favourites");

        // DELETE /api/favourites/{id}
        group.MapDelete("/{id:guid}", async (
            Guid id,
            ICurrentUser currentUser,
            IFavouriteRepository repo,
            CancellationToken ct) =>
        {
            await repo.RemoveAsync(id, currentUser.UserId, ct);
            return Results.NoContent();
        })
        .WithName("RemoveFavourite")
        .WithSummary("Remove an item from the current user's favourites");

        return app;
    }

    private record AddFavouriteRequest(string Type, string ItemKey, string? DisplayName);
}
