using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Adx;
using Kusto.Data.Common;

namespace Cirrova.Api.Endpoints;

public static class LogEndpoints
{
    public static IEndpointRouteBuilder MapLogEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/organisations/{id:guid}/logs")
            .WithTags("Logs")
            .RequireAuthorization();

        // GET /api/organisations/{id}/logs
        // Returns audit log entries for the organisation. Org owner only.
        group.MapGet("/", async (
            Guid id,
            IOrganisationRepository orgRepo,
            ICurrentUser currentUser,
            ICslQueryProvider queryClient,
            AdxOptions adxOptions,
            DateTime? from,
            DateTime? to,
            string? level,
            string? eventType,
            string? search,
            int take,
            CancellationToken ct) =>
        {
            var membership = await orgRepo.GetMembershipAsync(currentUser.UserId, id, ct);
            if (membership is null || !membership.IsOwner)
                return Results.Forbid();

            take = Math.Clamp(take, 1, 500);

            var fromUtc = (from ?? DateTime.UtcNow.AddDays(-1)).ToUniversalTime();
            var toUtc   = (to   ?? DateTime.UtcNow).ToUniversalTime();

            // Parameterised KQL — prevents injection from user-supplied search/filter values.
            const string kql = """
                declare query_parameters(
                    p_org_id:string,
                    p_from:datetime,
                    p_to:datetime,
                    p_level:string,
                    p_event_type:string,
                    p_search:string,
                    p_take:long
                );
                ApplicationLogs
                | where OrganisationId == p_org_id
                | where Timestamp between (p_from .. p_to)
                | where isempty(p_level)      or Level     == p_level
                | where isempty(p_event_type) or EventType == p_event_type
                | where isempty(p_search)     or RenderedMessage contains p_search
                | order by Timestamp desc
                | take p_take
                | project Timestamp, Level, EventType, RenderedMessage, UserId, Exception, IpAddress, UserAgent, Properties = tostring(Properties)
                """;

            var crp = new ClientRequestProperties();
            crp.SetParameter("p_org_id",     id.ToString());
            crp.SetParameter("p_from",       fromUtc);
            crp.SetParameter("p_to",         toUtc);
            crp.SetParameter("p_level",      level      ?? "");
            crp.SetParameter("p_event_type", eventType  ?? "");
            crp.SetParameter("p_search",     search     ?? "");
            crp.SetParameter("p_take",       (long)take);

            try
            {
                using var reader = await queryClient.ExecuteQueryAsync(adxOptions.Database, kql, crp, ct);
                var rows = new List<object>();
                while (reader.Read())
                {
                    rows.Add(new
                    {
                        timestamp       = reader.GetDateTime(0),
                        level           = reader.IsDBNull(1) ? null : reader.GetString(1),
                        eventType       = reader.IsDBNull(2) ? null : reader.GetString(2),
                        renderedMessage = reader.IsDBNull(3) ? null : reader.GetString(3),
                        userId          = reader.IsDBNull(4) ? null : reader.GetString(4),
                        exception       = reader.IsDBNull(5) ? null : reader.GetString(5),
                        ipAddress       = reader.IsDBNull(6) ? null : reader.GetString(6),
                        userAgent       = reader.IsDBNull(7) ? null : reader.GetString(7),
                        properties      = reader.IsDBNull(8) ? null : reader.GetString(8),
                    });
                }
                return Results.Ok(rows);
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("GetOrganisationLogs")
        .WithSummary("Query audit log entries for an organisation (org owner only)");

        return app;
    }
}
