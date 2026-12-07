using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models;

namespace Cirrova.Api.Endpoints;

public static class BudgetEndpoints
{
    public static IEndpointRouteBuilder MapBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/budgets")
            .WithTags("Budgets")
            .RequireAuthorization();

        // GET /api/budgets
        group.MapGet("/", async (
            IBudgetRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            int skip = 0,
            int take = 50,
            BudgetScope? scope = null,
            BudgetPeriod? period = null,
            Guid? tenancyId = null) =>
        {
            take = Math.Clamp(take, 1, 200);
            skip = Math.Max(0, skip);

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            var filter = new BudgetFilter(scope, period, tenancyId, allowedTenancyIds, currentUser.OrganisationId);
            var (items, total) = await repo.GetFilteredAsync(filter, skip, take, ct);

            var projected = items.Select(bws => ProjectBudget(bws));

            return Results.Ok(new { skip, take, total, items = projected });
        })
        .WithName("GetBudgets")
        .WithSummary("List budgets with current-period spend. Visible to all authenticated users.");

        // GET /api/budgets/can-manage
        group.MapGet("/can-manage", async (
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (currentUser.IsOrgOwner)
                return Results.Ok(new { canManage = true, canManageTagBudgets = true });

            var memberships = await orgRepo.GetTenancyMembershipsForUserAsync(currentUser.UserId, currentUser.OrganisationId, ct);
            var canManage = memberships.Any(m => m.Role is TenancyRole.Admin or TenancyRole.Editor);
            var canManageTagBudgets = canManage &&
                await orgRepo.IsUserAdminOrEditorOnAllTenanciesAsync(currentUser.UserId, currentUser.OrganisationId, ct);

            return Results.Ok(new { canManage, canManageTagBudgets });
        })
        .WithName("CanManageBudgets")
        .WithSummary("Check whether the current user can create/edit/delete budgets");

        // GET /api/budgets/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            IBudgetRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var bws = await repo.GetByIdAsync(id, ct);
            if (bws is null) return Results.NotFound();

            var allowedTenancyIds = await TenancyAccessHelper.GetAllowedTenancyIdsAsync(currentUser, orgRepo, ct);
            if (!CanAccessBudget(bws.Budget, allowedTenancyIds, currentUser.OrganisationId))
                return Results.NotFound();

            return Results.Ok(ProjectBudget(bws));
        })
        .WithName("GetBudget")
        .WithSummary("Get a single budget with current-period spend");

        // POST /api/budgets
        group.MapPost("/", async (
            CreateBudgetRequest request,
            IBudgetRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            ITenancyRepository tenancyRepo,
            CancellationToken ct) =>
        {
            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null)
                return Results.Problem("Organisation not found.", statusCode: 500);

            if (!OrgLicenceEntitlements.For(org).BudgetsAndAlerts)
                return Results.Problem("Budgets and alerts are not available on your current plan. Please upgrade to Control or above.", statusCode: 403);

            Budget budget;

            switch (request.Scope)
            {
                case BudgetScope.TagCollection:
                {
                    if (string.IsNullOrWhiteSpace(request.TagKey))
                        return Results.BadRequest(new { error = "TagKey is required for tag collection budgets." });

                    if (!await HasOrgWideBudgetWriteAccessAsync(currentUser, orgRepo, ct))
                        return Results.Forbid();

                    budget = new Budget
                    {
                        OrganisationId = currentUser.OrganisationId,
                        TagKey = request.TagKey.Trim(),
                        TagValue = string.IsNullOrWhiteSpace(request.TagValue) ? null : request.TagValue.Trim(),
                        Scope = BudgetScope.TagCollection,
                        Period = request.Period,
                        Amount = request.Amount,
                        Currency = request.Currency,
                        Name = request.Name,
                        CreatedByUserId = currentUser.UserId,
                        AlertThresholdsJson = SerializeInts(request.AlertThresholds),
                        AlertRecipientUserIdsJson = SerializeGuids(request.AlertRecipientUserIds),
                    };
                    break;
                }

                case BudgetScope.Tenancy:
                {
                    if (!request.TenancyId.HasValue)
                        return Results.BadRequest(new { error = "TenancyId is required for tenancy-scope budgets." });

                    if (!await HasTenancyBudgetWriteAccessAsync(currentUser, orgRepo, request.TenancyId.Value, ct))
                        return Results.Forbid();

                    var subTotal = await repo.GetSubscriptionBudgetsTotalForTenancyAsync(
                        request.TenancyId.Value, request.Period, ct);
                    if (request.Amount < subTotal)
                        return Results.BadRequest(new
                        {
                            error = $"The tenancy budget amount ({request.Amount:N2} {request.Currency}) cannot be less than the sum of its subscription budgets ({subTotal:N2} {request.Currency})."
                        });

                    var tenancy = await tenancyRepo.GetByIdAsync(request.TenancyId.Value, ct);
                    budget = new Budget
                    {
                        TenancyId = request.TenancyId.Value,
                        TenancyName = tenancy?.Name ?? string.Empty,
                        OrganisationId = currentUser.OrganisationId,
                        Scope = BudgetScope.Tenancy,
                        Period = request.Period,
                        Amount = request.Amount,
                        Currency = request.Currency,
                        Name = request.Name,
                        CreatedByUserId = currentUser.UserId,
                        AlertThresholdsJson = SerializeInts(request.AlertThresholds),
                        AlertRecipientUserIdsJson = SerializeGuids(request.AlertRecipientUserIds),
                    };
                    break;
                }

                default:
                {
                    // Subscription or ResourceGroup scope
                    if (!request.TenancyId.HasValue)
                        return Results.BadRequest(new { error = "TenancyId is required for subscription and resource-group budgets." });

                    if (request.Scope == BudgetScope.Subscription)
                    {
                        if (request.SubscriptionTargets is not { Length: > 0 })
                            return Results.BadRequest(new { error = "At least one subscription target is required." });
                    }
                    else
                    {
                        if (request.ResourceGroupTargets is not { Length: > 0 })
                            return Results.BadRequest(new { error = "At least one resource group target is required." });
                    }

                    if (!await HasTenancyBudgetWriteAccessAsync(currentUser, orgRepo, request.TenancyId.Value, ct))
                        return Results.Forbid();

                    var tenancy = await tenancyRepo.GetByIdAsync(request.TenancyId.Value, ct);
                    budget = new Budget
                    {
                        TenancyId = request.TenancyId.Value,
                        TenancyName = tenancy?.Name ?? string.Empty,
                        OrganisationId = currentUser.OrganisationId,
                        Scope = request.Scope,
                        SubscriptionTargetsJson = request.Scope == BudgetScope.Subscription
                            ? JsonSerializer.Serialize(request.SubscriptionTargets)
                            : JsonSerializer.Serialize(
                                (request.ResourceGroupTargets ?? [])
                                .Select(rg => new BudgetSubscriptionTarget(rg.SubscriptionId, rg.SubscriptionName))
                                .DistinctBy(s => s.Id)
                                .ToArray()),
                        ResourceGroupTargetsJson = request.Scope == BudgetScope.ResourceGroup
                            ? JsonSerializer.Serialize(request.ResourceGroupTargets)
                            : null,
                        Period = request.Period,
                        Amount = request.Amount,
                        Currency = request.Currency,
                        Name = request.Name,
                        CreatedByUserId = currentUser.UserId,
                        AlertThresholdsJson = SerializeInts(request.AlertThresholds),
                        AlertRecipientUserIdsJson = SerializeGuids(request.AlertRecipientUserIds),
                    };
                    break;
                }
            }

            await repo.CreateAsync(budget, ct);
            auditLogger.BudgetCreated(budget.Id, budget.Name, budget.Scope.ToString(), currentUser.OrganisationId, currentUser.UserId);
            return Results.CreatedAtRoute("GetBudget", new { id = budget.Id }, new { budget.Id });
        })
        .WithName("CreateBudget")
        .WithSummary("Create a budget. Requires org owner, tenancy admin, or tenancy editor role.");

        // PUT /api/budgets/{id}
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateBudgetRequest request,
            IBudgetRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var existing = await repo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();

            var budget = existing.Budget;

            var hasAccess = budget.Scope == BudgetScope.TagCollection
                ? await HasOrgWideBudgetWriteAccessAsync(currentUser, orgRepo, ct)
                : budget.TenancyId.HasValue && await HasTenancyBudgetWriteAccessAsync(currentUser, orgRepo, budget.TenancyId.Value, ct);

            if (!hasAccess) return Results.Forbid();

            if (budget.Scope == BudgetScope.Tenancy && budget.TenancyId.HasValue)
            {
                var subTotal = await repo.GetSubscriptionBudgetsTotalForTenancyAsync(
                    budget.TenancyId.Value, request.Period, ct);
                if (request.Amount < subTotal)
                    return Results.BadRequest(new
                    {
                        error = $"The tenancy budget amount ({request.Amount:N2} {budget.Currency}) cannot be less than the sum of its subscription budgets ({subTotal:N2} {budget.Currency})."
                    });
            }

            budget.Name = request.Name;
            budget.Amount = request.Amount;
            budget.Period = request.Period;
            budget.AlertThresholdsJson = SerializeInts(request.AlertThresholds);
            budget.AlertRecipientUserIdsJson = SerializeGuids(request.AlertRecipientUserIds);

            var ok = await repo.UpdateAsync(budget, ct);
            if (ok) auditLogger.BudgetUpdated(budget.Id, budget.Name, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("UpdateBudget")
        .WithSummary("Update a budget. Requires org owner, tenancy admin, or tenancy editor role.");

        // DELETE /api/budgets/{id}
        group.MapDelete("/{id:guid}", async (
            Guid id,
            IBudgetRepository repo,
            IAuditLogger auditLogger,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            var existing = await repo.GetByIdAsync(id, ct);
            if (existing is null) return Results.NotFound();

            var budget = existing.Budget;

            var hasAccess = budget.Scope == BudgetScope.TagCollection
                ? await HasOrgWideBudgetWriteAccessAsync(currentUser, orgRepo, ct)
                : budget.TenancyId.HasValue && await HasTenancyBudgetWriteAccessAsync(currentUser, orgRepo, budget.TenancyId.Value, ct);

            if (!hasAccess) return Results.Forbid();

            var ok = await repo.DeleteAsync(id, ct);
            if (ok) auditLogger.BudgetDeleted(budget.Id, budget.Name, currentUser.OrganisationId, currentUser.UserId);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteBudget")
        .WithSummary("Delete a budget. Requires org owner, tenancy admin, or tenancy editor role.");

        return app;
    }

    // -----------------------------------------------------------------------
    // Access helpers
    // -----------------------------------------------------------------------

    /// <summary>Checks that the user is an org owner or has Admin/Editor on the given tenancy.</summary>
    private static async Task<bool> HasTenancyBudgetWriteAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        Guid tenancyId,
        CancellationToken ct)
    {
        // The organisation boundary is checked first: an owner of one organisation
        // must not inherit access to another organisation's tenancies.
        if (!await TenancyAccessHelper.IsTenancyInCurrentOrgAsync(currentUser, orgRepo, tenancyId, ct))
            return false;

        if (currentUser.IsOrgOwner) return true;
        var membership = await orgRepo.GetTenancyMembershipAsync(currentUser.UserId, tenancyId, ct);
        return membership?.Role is TenancyRole.Admin or TenancyRole.Editor;
    }

    /// <summary>
    /// Checks that the user can manage org-wide tag collection budgets:
    /// org owner OR Admin/Editor on every tenancy in the org.
    /// </summary>
    private static async Task<bool> HasOrgWideBudgetWriteAccessAsync(
        ICurrentUser currentUser,
        IOrganisationRepository orgRepo,
        CancellationToken ct)
    {
        if (currentUser.IsOrgOwner) return true;
        return await orgRepo.IsUserAdminOrEditorOnAllTenanciesAsync(
            currentUser.UserId, currentUser.OrganisationId, ct);
    }

    /// <summary>Returns true if the user is allowed to see the given budget.</summary>
    private static bool CanAccessBudget(Budget budget, IReadOnlyList<Guid> allowedTenancyIds, Guid organisationId)
    {
        if (budget.Scope == BudgetScope.TagCollection)
            return budget.OrganisationId == organisationId;

        return budget.TenancyId.HasValue && allowedTenancyIds.Contains(budget.TenancyId.Value);
    }

    // -----------------------------------------------------------------------
    // Projection helper
    // -----------------------------------------------------------------------

    private static object ProjectBudget(BudgetWithSpend bws) => new
    {
        bws.Budget.Id,
        bws.Budget.Name,
        bws.Budget.TenancyId,
        bws.Budget.TenancyName,
        bws.Budget.OrganisationId,
        SubscriptionTargets = DeserializeTargets(bws.Budget.SubscriptionTargetsJson),
        ResourceGroupTargets = DeserializeRgTargets(bws.Budget.ResourceGroupTargetsJson),
        bws.Budget.TagKey,
        bws.Budget.TagValue,
        bws.Budget.Scope,
        bws.Budget.Period,
        bws.Budget.Amount,
        bws.Budget.Currency,
        bws.CurrentSpend,
        bws.PercentUsed,
        bws.PeriodStart,
        bws.PeriodEnd,
        bws.Budget.CreatedAt,
        bws.Budget.UpdatedAt,
        AlertThresholds = DeserializeInts(bws.Budget.AlertThresholdsJson),
        AlertRecipientUserIds = DeserializeGuids(bws.Budget.AlertRecipientUserIdsJson),
    };

    // -----------------------------------------------------------------------
    // Request DTOs
    // -----------------------------------------------------------------------

    public record CreateBudgetRequest(
        BudgetScope Scope,
        BudgetPeriod Period,
        decimal Amount,
        string Currency,
        Guid? TenancyId = null,
        string? Name = null,
        BudgetSubscriptionTarget[]? SubscriptionTargets = null,
        BudgetResourceGroupTarget[]? ResourceGroupTargets = null,
        string? TagKey = null,
        string? TagValue = null,
        int[]? AlertThresholds = null,
        Guid[]? AlertRecipientUserIds = null);

    public record UpdateBudgetRequest(
        string? Name,
        decimal Amount,
        BudgetPeriod Period,
        int[]? AlertThresholds = null,
        Guid[]? AlertRecipientUserIds = null);

    // -----------------------------------------------------------------------
    // JSON helpers
    // -----------------------------------------------------------------------

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static int[] DeserializeInts(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<int[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static Guid[] DeserializeGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<Guid[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static BudgetSubscriptionTarget[] DeserializeTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<BudgetSubscriptionTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static BudgetResourceGroupTarget[] DeserializeRgTargets(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<BudgetResourceGroupTarget[]>(json, JsonOptions) ?? []; }
        catch { return []; }
    }

    private static string? SerializeInts(int[]? values)
        => values is { Length: > 0 } ? JsonSerializer.Serialize(values) : null;

    private static string? SerializeGuids(Guid[]? values)
        => values is { Length: > 0 } ? JsonSerializer.Serialize(values) : null;
}
