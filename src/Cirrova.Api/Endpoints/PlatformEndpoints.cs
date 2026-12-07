using Azure.Core;
using Azure.Security.KeyVault.Secrets;
using Azure.Storage.Blobs;
using Cirrova.Api.Extensions;
using Cirrova.Core.Enums;
using Cirrova.Core.Interfaces;
using Cirrova.Core.Models;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Email;
using Cirrova.Infrastructure.Reporting;
using Cirrova.Infrastructure.TimeSeries;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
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
            EmailServiceInfo emailInfo,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);
            return Results.Ok(new
            {
                settings.EmailSenderAddress,
                settings.EmailSenderDisplayName,
                IsEmailServiceConfigured = emailInfo.IsConfigured,
                EmailProvider = emailInfo.Provider.ToString(),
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
            IEmailService emailService,
            EmailServiceInfo emailInfo,
            CancellationToken ct) =>
        {
            var settings = await platformSettingsRepo.GetAsync(ct);

            if (string.IsNullOrWhiteSpace(settings.EmailSenderAddress))
                return Results.BadRequest(new { error = "No sender address has been configured." });

            if (!emailInfo.IsConfigured)
                return Results.Problem(
                    detail: "Email is not configured. Set Cirrova:Email:Smtp:Host (or the Graph settings).",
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
            IApplicationLogRepository logRepository,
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

            try
            {
                var entries = await logRepository.QueryAsync(new ApplicationLogQuery
                {
                    From           = fromUtc,
                    To             = toUtc,
                    OrganisationId = orgId,
                    SystemOnly     = platformOnly,
                    Level          = level,
                    EventType      = eventType,
                    Search         = search,
                    Take           = take,
                }, ct);

                return Results.Ok(entries.Select(e => new
                {
                    timestamp       = e.Timestamp,
                    level           = e.Level,
                    eventType       = e.EventType,
                    renderedMessage = e.RenderedMessage,
                    organisationId  = e.OrganisationId?.ToString(),
                    userId          = e.UserId?.ToString(),
                    exception       = e.Exception,
                    ipAddress       = e.IpAddress,
                    userAgent       = e.UserAgent,
                    properties      = e.Properties,
                }));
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
            TimeSeriesOptions timeSeriesOptions,
            StorageOptions storageOptions,
            EmailServiceInfo emailInfo,
            CancellationToken ct) =>
        {
            string? dbServer = null, dbName = null;
            try
            {
                var dbConn = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("CirrovaDb") ?? "");
                dbServer = string.IsNullOrEmpty(dbConn.Host) ? null : $"{dbConn.Host}:{dbConn.Port}";
                dbName = dbConn.Database;
            }
            catch (ArgumentException)
            {
                // Malformed connection string: show nothing rather than fail the page.
            }

            string? storageAccount = null, storageBlobEndpoint = null;
            var storageParts = (storageOptions.ConnectionString ?? "")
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

            string? timescaleVersion;
            try
            {
                timescaleVersion = await db.Database
                    .SqlQueryRaw<string>("SELECT extversion AS \"Value\" FROM pg_extension WHERE extname = 'timescaledb'")
                    .FirstOrDefaultAsync(ct);
            }
            catch { timescaleVersion = null; }

            var buildVersion = System.Reflection.Assembly.GetExecutingAssembly()
                .GetName().Version?.ToString() ?? "unknown";

            return Results.Ok(new
            {
                build = new { version = buildVersion },
                database = new { server = dbServer, database = dbName },
                dbStats  = new { costDataPoints = costDataPointCount, metricDataPoints = metricDataPointCount },
                keyVault = new { uri = configuration["KeyVaultUri"] },
                timeSeries = new { timescaleVersion, metricRetentionDays = timeSeriesOptions.MetricRetentionDays, logRetentionDays = timeSeriesOptions.LogRetentionDays },
                storage  = storageOptions.UseBlobStorage
                    ? new { type = "Azure Blob Storage", location = storageBlobEndpoint ?? storageAccount, containerName = (string?)storageOptions.ContainerName }
                    : new { type = "Local disk", location = (string?)storageOptions.ResolvedLocalPath, containerName = (string?)null },
                identity = new { managedIdentityClientId = configuration["ManagedIdentityClientId"] },
                email    = new { provider = emailInfo.IsConfigured ? emailInfo.Provider.ToString() : null, detail = emailInfo.Detail },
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
        .WithSummary("Admin: test connectivity to the PostgreSQL database");

        // POST /api/admin/platform/infrastructure/test/storage
        group.MapPost("/infrastructure/test/storage", async (
            StorageOptions storageOptions,
            CancellationToken ct) =>
        {
            try
            {
                if (storageOptions.UseBlobStorage)
                {
                    var client = new BlobServiceClient(storageOptions.ConnectionString);
                    await client.GetPropertiesAsync(ct);
                }
                else
                {
                    // Prove the folder is writable: create, then remove, a probe file.
                    var root = storageOptions.ResolvedLocalPath;
                    Directory.CreateDirectory(root);
                    var probe = Path.Combine(root, $".write-test-{Guid.NewGuid():N}");
                    await File.WriteAllTextAsync(probe, "ok", ct);
                    File.Delete(probe);
                }
                return Results.NoContent();
            }
            catch (Exception ex)
            {
                return Results.Problem(detail: ex.Message, statusCode: 503);
            }
        })
        .WithName("TestStorageConnection")
        .WithSummary("Admin: test that report storage (local folder or Blob Storage) is writable or reachable");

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
