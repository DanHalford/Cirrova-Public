using Azure.Core;
using Azure.Security.KeyVault.Secrets;
using Azure.Storage.Blobs;
using Cirrova.Api.Extensions;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Adx;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Reporting;
using Kusto.Data.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Azure.Identity;

namespace Cirrova.Api.Endpoints;

public static class PlatformEndpoints
{
    public static IEndpointRouteBuilder MapPlatformEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/admin/platform")
            .WithTags("Admin")
            .RequireAuthorization(AuthExtensions.OrgOwnerPolicy);

        // GET /api/admin/platform/email
        // Returns the platform-level email sender configuration.
        group.MapGet("/email", async (
            IPlatformSettingsRepository platformSettingsRepo,
            [Microsoft.AspNetCore.Mvc.FromServices] EmailOptions? emailOptions,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);
            return Results.Ok(new
            {
                settings.EmailSenderAddress,
                settings.EmailSenderDisplayName,
                IsEmailServiceConfigured = emailOptions is not null,
            });
        })
        .WithName("GetPlatformEmailSettings")
        .WithSummary("Admin: get platform-level email sender settings");

        // PATCH /api/admin/platform/email
        // Updates the platform-level email sender settings.
        group.MapPatch("/email", async (
            PlatformEmailSettingsRequest body,
            IPlatformSettingsRepository platformSettingsRepo,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);

            if (body.EmailSenderAddress is not null)
                settings.EmailSenderAddress = string.IsNullOrWhiteSpace(body.EmailSenderAddress)
                    ? null
                    : body.EmailSenderAddress.Trim();

            if (body.EmailSenderDisplayName is not null)
                settings.EmailSenderDisplayName = string.IsNullOrWhiteSpace(body.EmailSenderDisplayName)
                    ? null
                    : body.EmailSenderDisplayName.Trim();

            await platformSettingsRepo.UpsertAsync(settings, ct);

            return Results.Ok(new
            {
                settings.EmailSenderAddress,
                settings.EmailSenderDisplayName,
            });
        })
        .WithName("UpdatePlatformEmailSettings")
        .WithSummary("Admin: update platform-level email sender settings");

        // POST /api/admin/platform/email/test
        // Sends a test email to the requesting administrator.
        group.MapPost("/email/test", async (
            IPlatformSettingsRepository platformSettingsRepo,
            ICurrentUser currentUser,
            IUserRepository userRepo,
            IEmailService? emailService,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);

            if (string.IsNullOrWhiteSpace(settings.EmailSenderAddress))
                return Results.BadRequest(new { error = "No sender address has been configured." });

            if (emailService is null)
                return Results.Problem(
                    detail: "The email service is not configured. Ensure Cirrova:Email settings are populated.",
                    statusCode: 503);

            var user = await userRepo.GetByIdAsync(currentUser.UserId, ct);
            if (user is null) return Results.NotFound();

            var fromName = string.IsNullOrWhiteSpace(settings.EmailSenderDisplayName)
                ? settings.EmailSenderAddress
                : settings.EmailSenderDisplayName;

            var html = EmailTemplateRenderer.Render("test.html", new Dictionary<string, string>
            {
                ["organisation_name"] = "the platform",
                ["sender_address"]    = settings.EmailSenderAddress
            });

            await emailService.SendAsync(
                settings.EmailSenderAddress,
                fromName,
                user.Email,
                user.DisplayName,
                "Cirrova platform email test",
                html,
                cancellationToken: ct);

            return Results.NoContent();
        })
        .WithName("SendPlatformTestEmail")
        .WithSummary("Admin: send a test email to verify platform email settings");

        // GET /api/admin/platform/logs
        // Returns audit and system log entries. Supports filtering by level, event type, search
        // text, and a system-only flag (entries written by background services, with no
        // associated organisation).
        group.MapGet("/logs", async (
            ICslQueryProvider queryClient,
            AdxOptions adxOptions,
            DateTime? from,
            DateTime? to,
            string? level,
            string? eventType,
            string? search,
            Guid? orgId,
            CancellationToken ct,
            bool platformOnly = false,
            int take = 100
            ) =>
        {
            take = Math.Clamp(take, 1, 500);

            var fromUtc = (from ?? DateTime.UtcNow.AddDays(-1)).ToUniversalTime();
            var toUtc   = (to   ?? DateTime.UtcNow).ToUniversalTime();

            const string kql = """
                declare query_parameters(
                    p_org_id:string,
                    p_from:datetime,
                    p_to:datetime,
                    p_level:string,
                    p_event_type:string,
                    p_search:string,
                    p_platform_only:bool,
                    p_take:long
                );
                ApplicationLogs
                | where Timestamp between (p_from .. p_to)
                | where isempty(p_org_id)    or OrganisationId == p_org_id
                | where not(p_platform_only) or isempty(OrganisationId)
                | where isempty(p_level)      or Level     == p_level
                | where isempty(p_event_type) or EventType == p_event_type
                | where isempty(p_search)     or RenderedMessage contains p_search
                | order by Timestamp desc
                | take p_take
                | project Timestamp, Level, EventType, RenderedMessage, OrganisationId, UserId, Exception, IpAddress, UserAgent, Properties = tostring(Properties)
                """;

            var crp = new ClientRequestProperties();
            crp.SetParameter("p_org_id",       orgId.HasValue ? orgId.Value.ToString() : "");
            crp.SetParameter("p_from",         fromUtc);
            crp.SetParameter("p_to",           toUtc);
            crp.SetParameter("p_level",        level      ?? "");
            crp.SetParameter("p_event_type",   eventType  ?? "");
            crp.SetParameter("p_search",       search     ?? "");
            crp.SetParameter("p_platform_only", platformOnly);
            crp.SetParameter("p_take",         (long)take);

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
                        organisationId  = reader.IsDBNull(4) ? null : reader.GetString(4),
                        userId          = reader.IsDBNull(5) ? null : reader.GetString(5),
                        exception       = reader.IsDBNull(6) ? null : reader.GetString(6),
                        ipAddress       = reader.IsDBNull(7) ? null : reader.GetString(7),
                        userAgent       = reader.IsDBNull(8) ? null : reader.GetString(8),
                        properties      = reader.IsDBNull(9) ? null : reader.GetString(9),
                    });
                }
                return Results.Ok(rows);
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("GetPlatformLogs")
        .WithSummary("Admin: query audit and system log entries");

        // GET /api/admin/platform/infrastructure
        group.MapGet("/infrastructure", async (
            IConfiguration configuration,
            CirrovaDbContext db,
            IResourceMetricDataPointRepository metricRepo,
            CancellationToken ct) =>
        {
            var dbConnStr = configuration.GetConnectionString("CirrovaDb") ?? "";
            string? dbServer = null, dbName = null;
            foreach (var part in dbConnStr.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv.Length != 2) continue;
                var key = kv[0].Trim();
                var val = kv[1].Trim();
                if (key.Equals("Server", StringComparison.OrdinalIgnoreCase) ||
                    key.Equals("Data Source", StringComparison.OrdinalIgnoreCase))
                    dbServer = val;
                else if (key.Equals("Database", StringComparison.OrdinalIgnoreCase) ||
                         key.Equals("Initial Catalog", StringComparison.OrdinalIgnoreCase))
                    dbName = val;
            }

            var storageConnStr = configuration["Cirrova:Storage:ConnectionString"] ?? "";
            string? storageAccount = null, storageBlobEndpoint = null;
            var storageParts = storageConnStr
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Split('=', 2))
                .Where(p => p.Length == 2)
                .ToDictionary(p => p[0].Trim(), p => p[1].Trim(), StringComparer.OrdinalIgnoreCase);
            if (storageParts.TryGetValue("AccountName", out var accountName))
            {
                storageAccount = accountName;
                var suffix = storageParts.TryGetValue("EndpointSuffix", out var s) ? s : "core.windows.net";
                storageBlobEndpoint = $"https://{accountName}.blob.{suffix}";
            }

            var costDataPointCount = await db.ResourceDailyCosts.LongCountAsync(ct);
            long? metricDataPointCount;
            try { metricDataPointCount = await metricRepo.CountAsync(ct); }
            catch { metricDataPointCount = null; }

            var buildVersion = System.Reflection.Assembly.GetExecutingAssembly()
                .GetName().Version?.ToString() ?? "unknown";

            return Results.Ok(new
            {
                build = new { version = buildVersion },
                database = new { server = dbServer, database = dbName },
                dbStats  = new { costDataPoints = costDataPointCount, metricDataPoints = metricDataPointCount },
                keyVault = new { uri = configuration["KeyVaultUri"] },
                adx      = new { clusterUri = configuration["Cirrova:Adx:ClusterUri"], database = configuration["Cirrova:Adx:Database"] },
                storage  = new { accountName = storageAccount, blobEndpoint = storageBlobEndpoint, containerName = configuration["Cirrova:Storage:ContainerName"] },
                identity = new { managedIdentityClientId = configuration["ManagedIdentityClientId"] },
                email    = new { tenantId = configuration["Cirrova:Email:TenantId"], clientId = configuration["Cirrova:Email:ClientId"] },
                collection = new { currencyCode = configuration["Cirrova:Collection:CurrencyCode"], maxConcurrentSubscriptions = configuration["Cirrova:Collection:MaxConcurrentSubscriptions"] }
            });
        })
        .WithName("GetInfrastructure")
        .WithSummary("Admin: get non-secret infrastructure connection details");

        // POST /api/admin/platform/infrastructure/test/sql
        group.MapPost("/infrastructure/test/sql", async (
            CirrovaDbContext db,
            CancellationToken ct) =>
        {
            try
            {
                var ok = await db.Database.CanConnectAsync(ct);
                return ok
                    ? Results.NoContent()
                    : Results.Problem(detail: "CanConnectAsync returned false.", statusCode: 503);
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestSqlConnection")
        .WithSummary("Admin: test connectivity to the SQL database");

        // POST /api/admin/platform/infrastructure/test/adx
        group.MapPost("/infrastructure/test/adx", async (
            ICslQueryProvider queryClient,
            AdxOptions adxOptions,
            CancellationToken ct) =>
        {
            try
            {
                using var reader = await queryClient.ExecuteQueryAsync(
                    adxOptions.Database, "print now()", new ClientRequestProperties());
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestAdxConnection")
        .WithSummary("Admin: test connectivity to Azure Data Explorer");

        // POST /api/admin/platform/infrastructure/test/storage
        group.MapPost("/infrastructure/test/storage", async (
            [FromServices] StorageOptions? storageOptions,
            CancellationToken ct) =>
        {
            if (storageOptions is null || string.IsNullOrWhiteSpace(storageOptions.ConnectionString))
                return Results.Problem(detail: "Blob Storage is not configured.", statusCode: 503);

            try
            {
                var client = new BlobServiceClient(storageOptions.ConnectionString);
                await client.GetPropertiesAsync(ct);
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestStorageConnection")
        .WithSummary("Admin: test connectivity to Azure Blob Storage");

        // POST /api/admin/platform/infrastructure/test/keyvault
        group.MapPost("/infrastructure/test/keyvault", async (
            IConfiguration configuration,
            CancellationToken ct) =>
        {
            var kvUri = configuration["KeyVaultUri"];
            if (string.IsNullOrWhiteSpace(kvUri))
                return Results.Problem(detail: "Key Vault URI is not configured.", statusCode: 503);

            try
            {
                var kvCredential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
                {
                    ManagedIdentityClientId = configuration["ManagedIdentityClientId"]
                });
                var client = new SecretClient(new Uri(kvUri), kvCredential);
                await using var enumerator = client.GetPropertiesOfSecretsAsync(ct).GetAsyncEnumerator(ct);
                await enumerator.MoveNextAsync();
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestKeyVaultConnection")
        .WithSummary("Admin: test connectivity to Azure Key Vault");

        // POST /api/admin/platform/anomalies/detect
        // Manually triggers anomaly detection for a specific tenancy.
        group.MapPost("/anomalies/detect", async (
            [Microsoft.AspNetCore.Mvc.FromBody] DetectAnomaliesRequest body,
            ICostAnomalyDetector detector,
            CirrovaDbContext db,
            CancellationToken ct) =>
        {
            var subscriptionIds = await db.AzureSubscriptions
                .AsNoTracking()
                .Where(s => s.TenancyId == body.TenancyId)
                .Select(s => s.SubscriptionId)
                .ToListAsync(ct);

            if (subscriptionIds.Count == 0)
                return Results.NotFound(new { error = "No subscriptions found for the specified tenancy." });

            await detector.DetectAsync(subscriptionIds, ct);
            return Results.Ok(new { subscriptionCount = subscriptionIds.Count });
        })
        .WithName("TriggerAnomalyDetection")
        .WithSummary("Admin: manually trigger anomaly detection for a tenancy");

        return app;
    }
}

/// <summary>Request body for PATCH /api/admin/platform/email.</summary>
file sealed class PlatformEmailSettingsRequest
{
    public string? EmailSenderAddress { get; init; }
    public string? EmailSenderDisplayName { get; init; }
}

/// <summary>Request body for POST /api/admin/platform/anomalies/detect.</summary>
file sealed class DetectAnomaliesRequest
{
    public Guid TenancyId { get; init; }
}
