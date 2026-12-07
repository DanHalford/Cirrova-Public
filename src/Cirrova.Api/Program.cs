using System.Text.Json.Serialization;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Cirrova.Api.Background;
using Cirrova.Api.Endpoints;
using Cirrova.Api.Endpoints.Public;
using Cirrova.Api.Extensions;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Cirrova.Api.Json;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Adx;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Extensions;
using Cirrova.Infrastructure.Logging;
using Kusto.Ingest;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Sinks.PeriodicBatching;

var builder = WebApplication.CreateBuilder(args);

// Serilog — configured after infrastructure DI so the ADX sink can reuse the
// shared IKustoIngestClient and AdxOptions already registered in the container.
builder.Host.UseSerilog((ctx, services, loggerConfig) =>
{
    loggerConfig
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console();

    var adxOptions = services.GetService<AdxOptions>();
    if (adxOptions is not null)
    {
        var ingestClient = services.GetRequiredService<IKustoIngestClient>();
        loggerConfig.WriteTo.Sink(new PeriodicBatchingSink(
            new AdxLogSink(ingestClient, adxOptions.Database),
            new PeriodicBatchingSinkOptions
            {
                BatchSizeLimit = 50,
                Period         = TimeSpan.FromSeconds(10),
                QueueLimit     = 5000
            }));
    }
});

// Key Vault — loaded early so all subsequent config reads (ADX, JWT, etc.) can use its secrets.
// Skipped in Development: appsettings.Development.json provides all local overrides, and loading
// Key Vault last would override the LocalDB connection string with the Azure SQL one.
// Production: Managed Identity replaces the need for explicit credentials.
var keyVaultUri = builder.Configuration["KeyVaultUri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri) && !builder.Environment.IsDevelopment())
{
    // ManagedIdentityClientId must be set as an App Setting (not sourced from Key Vault —
    // it is needed to authenticate to Key Vault in the first place).
    var managedIdentityClientId = builder.Configuration["ManagedIdentityClientId"];
    if (string.IsNullOrWhiteSpace(managedIdentityClientId))
        Console.Error.WriteLine("[Startup] WARNING: ManagedIdentityClientId is not set. " +
            "Key Vault authentication will fall back to system-assigned identity or fail.");

    try
    {
        Console.WriteLine($"[Startup] Loading configuration from Key Vault: {keyVaultUri}");
        builder.Configuration.AddAzureKeyVault(
            new Uri(keyVaultUri),
            new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ManagedIdentityClientId = managedIdentityClientId
            }));
        Console.WriteLine("[Startup] Key Vault configuration loaded successfully.");
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[Startup] ERROR: Failed to load Key Vault configuration: {ex.Message}");
        Console.Error.WriteLine(ex.ToString());
        // Do not rethrow — the app will start but secrets will be missing.
        // Critical config validation below will surface which values are absent.
    }
}

// Infrastructure (EF Core, Azure collection, repositories)
builder.Services.AddCirrovaInfrastructure(builder.Configuration);

// Authentication + authorisation (JWT bearer + API key scheme)
builder.Services.AddCirrovaAuth(builder.Configuration);

// Background collection services
builder.Services.AddHostedService<CollectionBackgroundService>();
builder.Services.AddHostedService<PostProcessingBackgroundService>();
builder.Services.AddHostedService<ScheduledCollectionBackgroundService>();
builder.Services.AddHostedService<ReportBackgroundService>();
builder.Services.AddHostedService<ScheduledReportBackgroundService>();
builder.Services.AddHostedService<DataRetentionBackgroundService>();
builder.Services.AddHostedService<TrialNudgeBackgroundService>();
builder.Services.AddHostedService<LicenceExpiryBackgroundService>();
builder.Services.AddHostedService<WebhookRetryBackgroundService>();
builder.Services.AddHostedService<SnapshotRunWatchdogBackgroundService>();
builder.Services.AddHostedService<CredentialValidationBackgroundService>();
builder.Services.AddHostedService<WeeklyDigestBackgroundService>();

// HTTP client factory — used by background services that call external APIs (e.g. trial nudge emails)
builder.Services.AddHttpClient();

// JSON serialisation options shared by all minimal-API endpoints.
// • JsonStringEnumConverter — accept enum values as strings ("ServicePrincipalSecret")
//   OR integers (0) in request bodies, and return them as strings in responses.
//   Without this, nullable enum properties (e.g. CredentialType? in UpdateTenancyRequest)
//   silently deserialise to null when the client sends a string name, causing optional
//   code paths (such as credential replacement) to be silently skipped.
// • UtcDateTimeJsonConverter — always emit DateTime values with a UTC 'Z' suffix.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
    options.SerializerOptions.Converters.Add(new UtcDateTimeJsonConverter());
});

// Data protection — persist keys to Azure Blob Storage so they survive restarts,
// redeployments, and new app service instances. Keys encrypted on one instance can
// then be decrypted on any other. Falls back to ephemeral local storage in Development.
var dpBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("cirrova");

var dpStorageConnectionString = builder.Configuration["Cirrova:Storage:ConnectionString"];
if (!string.IsNullOrWhiteSpace(dpStorageConnectionString) && !builder.Environment.IsDevelopment())
{
    // appsettings.json ships a non-empty placeholder that Key Vault is expected to override.
    // If the secret is missing (or the Key Vault load above failed) the placeholder survives,
    // and BlobClient throws FormatException — which would otherwise kill the app at startup.
    if (dpStorageConnectionString.StartsWith("PLACEHOLDER", StringComparison.OrdinalIgnoreCase))
    {
        Console.Error.WriteLine("[Startup] WARNING: Cirrova:Storage:ConnectionString is still the placeholder " +
            "(Key Vault secret 'Cirrova--Storage--ConnectionString' missing?). Data protection keys will be " +
            "ephemeral: sessions and antiforgery tokens will not survive a restart or scale-out.");
    }
    else
    {
        try
        {
            dpBuilder.PersistKeysToAzureBlobStorage(
                new Azure.Storage.Blobs.BlobClient(dpStorageConnectionString, "data-protection-keys", "keys.xml"));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[Startup] WARNING: Could not persist data protection keys to blob storage: {ex.Message}. " +
                "Falling back to ephemeral keys.");
        }
    }
}

// Don't advertise the server software ("Server: Kestrel").
builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

// HSTS (applied outside Development via app.UseHsts()). One year, subdomains included.
// Not submitted for preload — that is hard to undo and should be a deliberate decision.
builder.Services.AddHsts(options =>
{
    options.MaxAge            = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
});

// Razor Pages for UI
builder.Services.AddRazorPages();

// In-memory cache for expensive dashboard queries (resource types, resource groups, cost history)
builder.Services.AddMemoryCache();

// Rate limiting — public API only, partitioned by org
builder.Services.AddPublicApiRateLimiting();

// Native OpenAPI — public API document only, filtered to /api/public/v1 paths
builder.Services.AddOpenApi("v1", options =>
{
    options.ShouldInclude = (desc) =>
        desc.RelativePath?.StartsWith("api/public/v1", StringComparison.OrdinalIgnoreCase) == true;

    options.AddDocumentTransformer((document, context, ct) =>
    {
        document.Info = new OpenApiInfo
        {
            Title       = "Cirrova Public API",
            Version     = "v1",
            Description = "REST API for programmatic access to Cirrova monitoring and cost data.",
        };
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["ApiKey"] = new OpenApiSecurityScheme
        {
            Type        = SecuritySchemeType.ApiKey,
            In          = ParameterLocation.Header,
            Name        = "X-Api-Key",
            Description = "API key. Obtain a key from your Cirrova profile settings and pass it in the X-Api-Key header.",
        };
        // Apply ApiKey security to all operations
        document.Security =
        [
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("ApiKey", document, null!)] = []
            }
        ];
        return Task.CompletedTask;
    });
});

var app = builder.Build();

// Validate that critical secrets loaded from Key Vault are present.
// If any are missing, Key Vault authentication likely failed silently.
var criticalKeys = new[] { "Jwt:SigningKey", "ConnectionStrings:CirrovaDb" };
var missingKeys  = criticalKeys.Where(k => string.IsNullOrWhiteSpace(app.Configuration[k])).ToList();
if (missingKeys.Count > 0)
    app.Logger.LogError("Startup configuration validation failed. The following keys are missing — " +
        "Key Vault may not have loaded: {MissingKeys}", string.Join(", ", missingKeys));
else
    app.Logger.LogInformation("Startup configuration validation passed. All critical keys present.");

// Log licence status on startup so it's visible in the application log
var licenceService = app.Services.GetRequiredService<ILicenceService>();
app.Logger.LogInformation("Platform licence status: {Status}.", licenceService.Status);

// Resolve Beacon singleton now so its startup log fires through Serilog
app.Services.GetRequiredService<IBeaconWebhookService>();

// Auto-apply pending EF migrations on startup (dev convenience; remove for production deploy)
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CirrovaDbContext>();
    await db.Database.MigrateAsync();
}

// Load the Microsoft tag-support reference list. Runs in every environment (migrations are
// applied by script in production), is idempotent, and never overwrites admin overrides.
try
{
    using var seedScope = app.Services.CreateScope();
    var seedDb = seedScope.ServiceProvider.GetRequiredService<CirrovaDbContext>();
    await Cirrova.Infrastructure.Tagging.TagSupportSeeder.SeedAsync(seedDb, app.Logger);
}
catch (Exception ex)
{
    // Most likely the ResourceTypeTagSupport table does not exist yet (migration not applied).
    app.Logger.LogWarning(ex, "Tag support reference list could not be seeded; tag policy reports will treat every type as taggable until it is.");
}

// Public API spec + Scalar UI — always available (unauthenticated, spec is public by design)
app.MapOpenApi("/api/public/v1/openapi.json")
   .AllowAnonymous();

app.MapScalarApiReference("/api/public/docs", options =>
{
    options
        .WithTitle("Cirrova Public API")
        .WithOpenApiRoutePattern("/api/public/v1/openapi.json")
        .AddPreferredSecuritySchemes("ApiKey")
        .AddApiKeyAuthentication("ApiKey", auth => auth.WithValue(string.Empty));
})
.AllowAnonymous();

if (!app.Environment.IsDevelopment())
    app.UseHsts();
app.UseMiddleware<Cirrova.Api.Middleware.SecurityHeadersMiddleware>();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<Cirrova.Api.Middleware.LicenceEnforcementMiddleware>();
app.UseRateLimiter();



// Map all endpoint groups
app.MapAuthEndpoints();
app.MapMfaEndpoints();
app.MapPasskeyEndpoints();
app.MapOrganisationEndpoints();
app.MapRunEndpoints();
app.MapTenancyEndpoints();
app.MapResourceEndpoints();
app.MapSubscriptionEndpoints();
app.MapResourceGroupEndpoints();
app.MapFavouriteEndpoints();
app.MapRecommendationEndpoints();
app.MapCostAnomalyEndpoints();
app.MapNavBadgeEndpoints();
app.MapBudgetEndpoints();
app.MapSupportEndpoints();
app.MapTenancyEventEndpoints();
app.MapReportEndpoints();
app.MapTagPolicyEndpoints();
app.MapLogEndpoints();
app.MapLicenceEndpoints();
app.MapCostEndpoints();
app.MapPlatformEndpoints();
app.MapPublicApiV1Endpoints();
app.MapWebhookEndpoints();
app.MapAlertChannelEndpoints();
app.MapAlertRuleEndpoints();

// Razor Pages
app.MapRazorPages();

app.Run();
