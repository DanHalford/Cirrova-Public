using Cirrova.Core.Interfaces;

namespace Cirrova.Api.Endpoints;

public static class SupportEndpoints
{
    public static IEndpointRouteBuilder MapSupportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/support")
            .WithTags("Support")
            .RequireAuthorization();

        // POST /api/support/cases — submits a support case to Beacon on behalf of the current user.
        group.MapPost("/cases", async (
            SupportCaseRequest body,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IBeaconWebhookService beaconWebhook,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(body.Subject))
                return Results.BadRequest(new { error = "Subject is required." });

            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);

            var description = BuildDescription(body.Description, body.Page, body.UserAgent);

            var caseId = await beaconWebhook.SendSupportCaseAsync(
                organisationId:  currentUser.OrganisationId,
                subject:         body.Subject.Trim(),
                description:     description,
                type:            body.Type,
                priority:        null,
                correlationId:   Guid.NewGuid().ToString(),
                userId:          currentUser.UserId.ToString(),
                userEmail:       user?.Email,
                userName:        user?.DisplayName,
                ct:              ct);

            return Results.Ok(new { caseId });
        })
        .WithName("CreateSupportCase")
        .WithSummary("Submit a support case");

        return app;
    }

    private static string? BuildDescription(string? userDescription, string? page, string? userAgent)
    {
        var parts = new List<string>();

        if (!string.IsNullOrWhiteSpace(userDescription))
            parts.Add(userDescription.Trim());

        if (!string.IsNullOrWhiteSpace(page))
            parts.Add($"Page: {page.Trim()}");

        if (!string.IsNullOrWhiteSpace(userAgent))
            parts.Add($"Browser: {userAgent.Trim()}");

        return parts.Count > 0 ? string.Join("\n\n", parts) : null;
    }

    private sealed record SupportCaseRequest(
        string Subject,
        string? Description,
        string? Type,
        string? Page,
        string? UserAgent);
}
