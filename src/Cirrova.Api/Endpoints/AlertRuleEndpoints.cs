using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models.Alerting;

namespace Cirrova.Api.Endpoints;

public static class AlertRuleEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static IEndpointRouteBuilder MapAlertRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/alert-rules")
            .WithTags("Alerting")
            .RequireAuthorization();

        // GET /api/alert-rules
        group.MapGet("/", async (
            IAlertRuleRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct,
            AlertEventType? eventType = null) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (!OrgLicenceEntitlements.For(org).AlertRules)
                return Results.Problem("Alert rules require a Control licence or above.", statusCode: 403);

            var rules = await repo.GetByOrganisationAsync(currentUser.OrganisationId, eventType, ct);
            return Results.Ok(rules.Select(ProjectRule));
        })
        .WithName("GetAlertRules")
        .WithSummary("List alert rules for the organisation. Org admins only.");

        // GET /api/alert-rules/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            IAlertRuleRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var rule = await repo.GetByIdAsync(id, ct);
            if (rule is null || rule.OrganisationId != currentUser.OrganisationId) return Results.NotFound();

            return Results.Ok(ProjectRule(rule));
        })
        .WithName("GetAlertRule")
        .WithSummary("Get a single alert rule.");

        // POST /api/alert-rules
        group.MapPost("/", async (
            CreateAlertRuleRequest request,
            IAlertRuleRepository repo,
            IAlertChannelRepository channelRepo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (!OrgLicenceEntitlements.For(org).AlertRules)
                return Results.Problem("Alert rules require a Control licence or above.", statusCode: 403);

            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { error = "Name is required." });

            // Verify all channel IDs belong to this org
            if (request.ChannelIds is { Length: > 0 })
            {
                foreach (var channelId in request.ChannelIds)
                {
                    var ch = await channelRepo.GetByIdAsync(channelId, ct);
                    if (ch is null || ch.OrganisationId != currentUser.OrganisationId)
                        return Results.BadRequest(new { error = $"Channel {channelId} not found." });
                }
            }

            var rule = new AlertRule
            {
                OrganisationId = currentUser.OrganisationId,
                Name           = request.Name.Trim(),
                EventType      = request.EventType,
                IsEnabled      = request.IsEnabled ?? true,
                ScopeJson      = request.Scope is not null ? JsonSerializer.Serialize(request.Scope, JsonOptions) : null,
                ChannelIdsJson = request.ChannelIds is { Length: > 0 } ? JsonSerializer.Serialize(request.ChannelIds) : null,
            };

            await repo.CreateAsync(rule, ct);
            return Results.CreatedAtRoute("GetAlertRule", new { id = rule.Id }, ProjectRule(rule));
        })
        .WithName("CreateAlertRule")
        .WithSummary("Create an alert rule. Org admins only.");

        // PUT /api/alert-rules/{id}
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateAlertRuleRequest request,
            IAlertRuleRepository repo,
            IAlertChannelRepository channelRepo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var existing = await repo.GetByIdAsync(id, ct);
            if (existing is null || existing.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { error = "Name is required." });

            if (request.ChannelIds is { Length: > 0 })
            {
                foreach (var channelId in request.ChannelIds)
                {
                    var ch = await channelRepo.GetByIdAsync(channelId, ct);
                    if (ch is null || ch.OrganisationId != currentUser.OrganisationId)
                        return Results.BadRequest(new { error = $"Channel {channelId} not found." });
                }
            }

            existing.Name          = request.Name.Trim();
            existing.IsEnabled     = request.IsEnabled ?? existing.IsEnabled;
            existing.ScopeJson     = request.Scope is not null ? JsonSerializer.Serialize(request.Scope, JsonOptions) : existing.ScopeJson;
            existing.ChannelIdsJson = request.ChannelIds is not null ? JsonSerializer.Serialize(request.ChannelIds) : existing.ChannelIdsJson;

            var ok = await repo.UpdateAsync(existing, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("UpdateAlertRule")
        .WithSummary("Update an alert rule. Org admins only.");

        // DELETE /api/alert-rules/{id}
        group.MapDelete("/{id:guid}", async (
            Guid id,
            IAlertRuleRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var existing = await repo.GetByIdAsync(id, ct);
            if (existing is null || existing.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var ok = await repo.DeleteAsync(id, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("DeleteAlertRule")
        .WithSummary("Delete an alert rule. Org admins only.");

        // POST /api/alert-rules/{id}/test
        group.MapPost("/{id:guid}/test", async (
            Guid id,
            IAlertRuleRepository repo,
            IAlertDispatcher dispatcher,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (!OrgLicenceEntitlements.For(org).AlertRules)
                return Results.Problem("Alert rules require a Control licence or above.", statusCode: 403);

            var rule = await repo.GetByIdAsync(id, ct);
            if (rule is null || rule.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var results = await dispatcher.SendTestForRuleAsync(rule, ct);

            return Results.Ok(new
            {
                ruleName  = rule.Name,
                eventType = rule.EventType.ToString(),
                delivered = results.Count(r => r.Success),
                total     = results.Count,
                results   = results.Select(r => new
                {
                    channelId   = r.ChannelId,
                    channelName = r.ChannelName,
                    channelType = r.ChannelType?.ToString(),
                    success     = r.Success,
                    error       = r.Error,
                }),
            });
        })
        .WithName("TestAlertRule")
        .WithSummary("Send a sample notification to every channel on a rule. Org admins only.");

        // GET /api/alert-rules/{id}/deliveries
        group.MapGet("/{id:guid}/deliveries", async (
            Guid id,
            IAlertRuleRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct,
            int skip = 0,
            int take = 50) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var rule = await repo.GetByIdAsync(id, ct);
            if (rule is null || rule.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            take = Math.Clamp(take, 1, 200);
            skip = Math.Max(0, skip);

            var deliveries = await repo.GetDeliveriesAsync(id, skip, take, ct);
            return Results.Ok(new { skip, take, items = deliveries });
        })
        .WithName("GetAlertRuleDeliveries")
        .WithSummary("Get delivery history for an alert rule. Org admins only.");

        return app;
    }

    // -----------------------------------------------------------------------
    // Projection
    // -----------------------------------------------------------------------

    private static object ProjectRule(AlertRule r) => new
    {
        r.Id,
        r.OrganisationId,
        r.Name,
        r.EventType,
        r.IsEnabled,
        Scope = r.ScopeJson is not null
            ? JsonSerializer.Deserialize<AlertScope>(r.ScopeJson, JsonOptions)
            : null,
        ChannelIds = r.ChannelIdsJson is not null
            ? JsonSerializer.Deserialize<Guid[]>(r.ChannelIdsJson) ?? []
            : Array.Empty<Guid>(),
        r.CreatedAt,
        r.UpdatedAt,
    };

    // -----------------------------------------------------------------------
    // Request DTOs
    // -----------------------------------------------------------------------

    public record CreateAlertRuleRequest(
        string Name,
        AlertEventType EventType,
        AlertScope? Scope = null,
        Guid[]? ChannelIds = null,
        bool? IsEnabled = null);

    public record UpdateAlertRuleRequest(
        string Name,
        AlertScope? Scope = null,
        Guid[]? ChannelIds = null,
        bool? IsEnabled = null);
}
