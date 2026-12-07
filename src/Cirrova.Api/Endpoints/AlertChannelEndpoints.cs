using System.Text.Json;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Licensing;
using Cirrova.Core.Models.Alerting;

namespace Cirrova.Api.Endpoints;

public static class AlertChannelEndpoints
{
    public static IEndpointRouteBuilder MapAlertChannelEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/alert-channels")
            .WithTags("Alerting")
            .RequireAuthorization();

        // GET /api/alert-channels
        group.MapGet("/", async (
            IAlertChannelRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var org = await orgRepo.GetByIdAsync(currentUser.OrganisationId, ct);
            if (org is null) return Results.Problem("Organisation not found.", statusCode: 500);
            if (!OrgLicenceEntitlements.For(org).AlertRules)
                return Results.Problem("Alert rules require a Control licence or above.", statusCode: 403);

            var channels = await repo.GetByOrganisationAsync(currentUser.OrganisationId, ct);
            return Results.Ok(channels.Select(ProjectChannel));
        })
        .WithName("GetAlertChannels")
        .WithSummary("List alert channels for the organisation. Org admins only.");

        // GET /api/alert-channels/{id}
        group.MapGet("/{id:guid}", async (
            Guid id,
            IAlertChannelRepository repo,
            ICurrentUser currentUser,
            IOrganisationRepository orgRepo,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var channel = await repo.GetByIdAsync(id, ct);
            if (channel is null || channel.OrganisationId != currentUser.OrganisationId) return Results.NotFound();

            return Results.Ok(ProjectChannel(channel));
        })
        .WithName("GetAlertChannel")
        .WithSummary("Get a single alert channel.");

        // POST /api/alert-channels
        group.MapPost("/", async (
            CreateAlertChannelRequest request,
            IAlertChannelRepository repo,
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

            var configError = ValidateConfig(request.Type, request.Config);
            if (configError is not null)
                return Results.BadRequest(new { error = configError });

            var channel = new AlertChannel
            {
                OrganisationId = currentUser.OrganisationId,
                Name           = request.Name.Trim(),
                Type           = request.Type,
                IsEnabled      = request.IsEnabled ?? true,
                ConfigJson     = request.Config is not null ? JsonSerializer.Serialize(request.Config) : null,
            };

            await repo.CreateAsync(channel, ct);
            return Results.CreatedAtRoute("GetAlertChannel", new { id = channel.Id }, ProjectChannel(channel));
        })
        .WithName("CreateAlertChannel")
        .WithSummary("Create an alert channel. Org admins only.");

        // PUT /api/alert-channels/{id}
        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateAlertChannelRequest request,
            IAlertChannelRepository repo,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var existing = await repo.GetByIdAsync(id, ct);
            if (existing is null || existing.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            if (string.IsNullOrWhiteSpace(request.Name))
                return Results.BadRequest(new { error = "Name is required." });

            var configError = ValidateConfig(existing.Type, request.Config);
            if (configError is not null)
                return Results.BadRequest(new { error = configError });

            existing.Name      = request.Name.Trim();
            existing.IsEnabled = request.IsEnabled ?? existing.IsEnabled;
            existing.ConfigJson = request.Config is not null ? JsonSerializer.Serialize(request.Config) : existing.ConfigJson;

            var ok = await repo.UpdateAsync(existing, ct);
            return ok ? Results.NoContent() : Results.NotFound();
        })
        .WithName("UpdateAlertChannel")
        .WithSummary("Update an alert channel. Org admins only.");

        // DELETE /api/alert-channels/{id}
        group.MapDelete("/{id:guid}", async (
            Guid id,
            IAlertChannelRepository repo,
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
        .WithName("DeleteAlertChannel")
        .WithSummary("Delete an alert channel. Org admins only.");

        // POST /api/alert-channels/{id}/test
        group.MapPost("/{id:guid}/test", async (
            Guid id,
            IAlertChannelRepository repo,
            IAlertDispatcher dispatcher,
            ICurrentUser currentUser,
            CancellationToken ct) =>
        {
            if (!currentUser.IsOrgOwner) return Results.Forbid();

            var channel = await repo.GetByIdAsync(id, ct);
            if (channel is null || channel.OrganisationId != currentUser.OrganisationId)
                return Results.NotFound();

            var (success, error) = await dispatcher.SendTestToChannelAsync(channel, ct);
            return Results.Ok(new { success, error });
        })
        .WithName("TestAlertChannel")
        .WithSummary("Send a test notification to a channel. Org admins only.");

        return app;
    }

    // -----------------------------------------------------------------------
    // Validation
    // -----------------------------------------------------------------------

    private static string? ValidateConfig(AlertChannelType type, object? config)
    {
        if (config is null) return null;

        var json = JsonSerializer.Serialize(config);
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            return type switch
            {
                AlertChannelType.Email => ValidateEmailConfig(root),
                AlertChannelType.Teams or AlertChannelType.Slack => ValidateWebhookConfig(root),
                AlertChannelType.Webhook => ValidateCustomWebhookConfig(root),
                _ => null,
            };
        }
        catch { return "Invalid config JSON."; }
    }

    private static string? ValidateEmailConfig(JsonElement root)
    {
        if (!root.TryGetProperty("recipients", out var recs) || recs.ValueKind != JsonValueKind.Array)
            return "Email channel config must include a 'recipients' array.";
        if (recs.GetArrayLength() == 0)
            return "At least one recipient is required.";
        return null;
    }

    private static string? ValidateWebhookConfig(JsonElement root)
    {
        if (!root.TryGetProperty("webhookUrl", out var url) || string.IsNullOrWhiteSpace(url.GetString()))
            return "Teams/Slack channel config must include a 'webhookUrl'.";
        return null;
    }

    private static string? ValidateCustomWebhookConfig(JsonElement root)
    {
        if (!root.TryGetProperty("url", out var url) || string.IsNullOrWhiteSpace(url.GetString()))
            return "Webhook channel config must include a 'url'.";
        return null;
    }

    // -----------------------------------------------------------------------
    // Projection
    // -----------------------------------------------------------------------

    private static object ProjectChannel(AlertChannel c) => new
    {
        c.Id,
        c.OrganisationId,
        c.Name,
        c.Type,
        c.IsEnabled,
        Config = c.ConfigJson is not null
            ? JsonSerializer.Deserialize<object>(c.ConfigJson)
            : null,
        c.CreatedAt,
        c.UpdatedAt,
    };

    // -----------------------------------------------------------------------
    // Request DTOs
    // -----------------------------------------------------------------------

    public record CreateAlertChannelRequest(
        string Name,
        AlertChannelType Type,
        object? Config = null,
        bool? IsEnabled = null);

    public record UpdateAlertChannelRequest(
        string Name,
        object? Config = null,
        bool? IsEnabled = null);
}
