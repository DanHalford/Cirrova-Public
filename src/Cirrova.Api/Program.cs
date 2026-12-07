using System.Text.Json.Serialization;
using Azure.Extensions.AspNetCore.Configuration.Secrets;
using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Cirrova.Api.Background;
using Cirrova.Api.Endpoints;
using Cirrova.Api.Endpoints.Public;
using Cirrova.Api.Extensions;
using Cirrova.Api.FirstRun;
using Microsoft.OpenApi;
using Scalar.AspNetCore;
using Cirrova.Api.Json;
using Cirrova.Core.Interfaces;
using Cirrova.Infrastructure.Data;
using Cirrova.Infrastructure.Extensions;
using Cirrova.Infrastructure.Logging;
using Cirrova.Infrastructure.Setup;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Sinks.PeriodicBatching;

// First run: until a database is configured, serve only the setup wizard (/first-run/). It saves
// its settings to the install's settings file (data/cirrova.json) and stops, and the full app then
// starts in its place. Returns false when the process is stopped during setup.
var settingsPath = CirrovaSettingsFile.ResolvePath();
if (!await FirstRunHost.EnsureConfiguredAsync(args, settingsPath))
    return;

var builder = WebApplication.CreateBuilder(args);

// The settings file sits between appsettings*.json and environment variables, so an environment
// variable still overrides anything the wizard saved.
CirrovaSettingsFile.AddTo(builder.Configuration, settingsPath);

// Serilog — console, plus the ApplicationLogs table that backs the Activity log page.
// The PostgreSQL sink is registered in DI (AddInfrastructure) so it is disposed on shutdown.
builder.Host.UseSerilog((ctx, services, loggerConfig) =>
{
    loggerConfig
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .WriteTo.Console();

    var logSink = services.GetService<PostgresLogSink>();
    if (logSink is not null)
    {
        loggerConfig.WriteTo.Sink(new PeriodicBatchingSink(
            logSink,
            new PeriodicBatchingSinkOptions
            {
                BatchSizeLimit = 50,
                Period         = TimeSpan.FromSeconds(10),
                QueueLimit     = 5000
            }));
    }
});

// Azure Key Vault (optional). By default configuration comes from appsettings and environment
// variables (e.g. Cirrova__Oidc__ClientSecret). Set KeyVaultUri to also load secrets from Key
// Vault, authenticating with DefaultAzureCredential (managed identity when ManagedIdentityClientId
// is set). Skipped in Development so local overrides are not replaced by production secrets.
var keyVaultUri = builder.Configuration["KeyVaultUri"];
if (!string.IsNullOrWhiteSpace(keyVaultUri) && !builder.Environment.IsDevelopment())
{
    // ManagedIdentityClientId must be set as an App Setting (not sourced from Key Vault —
    // it is needed to authenticate to Key Vault in the first place).
    var managedIdentityClientId = builder.Configuration["ManagedIdentityClientId"];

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

// Session tokens need a signing key. When none is configured, generate one and save it to the
// settings file so sessions survive restarts. Installs with several instances must set
// Jwt:SigningKey explicitly so they all share it.
if (string.IsNullOrWhiteSpace(builder.Configuration[CirrovaSettingsFile.JwtSigningKeyKey]))
{
    var signingKey = CirrovaSettingsFile.GenerateSecret();
    try
    {
        CirrovaSettingsFile.Merge(settingsPath, new Dictionary<string, string?> { [CirrovaSettingsFile.JwtSigningKeyKey] = signingKey });
        Console.WriteLine($"[Startup] Generated a session signing key and saved it to {settingsPath}.");
    }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
    {
        Console.Error.WriteLine($"[Startup] WARNING: Could not save a generated signing key to {settingsPath} ({ex.Message}). " +
                                "Everyone will be signed out when Cirrova restarts; set Jwt:SigningKey to avoid this.");
    }
    builder.Configuration[CirrovaSettingsFile.JwtSigningKeyKey] = signingKey;
}

// Infrastructure (EF Core, Azure collection, repositories)
builder.Services.AddCirrovaInfrastructure(builder.Configuration);

// Email template images are served from this install, so emails need its public URL.
Cirrova.Infrastructure.Email.EmailTemplateRenderer.AssetBaseUrl =
    builder.Configuration["Cirrova:Platform:AppUrl"]?.TrimEnd('/') ?? string.Empty;

// Health probes: /health/live (process is up) and /health/ready (database reachable).
builder.Services.AddHealthChecks()
    .AddCheck<Cirrova.Api.Health.DatabaseHealthCheck>("database", tags: ["ready"]);

// Authentication + authorisation (JWT bearer + API key scheme)
builder.Services.AddCirrovaAuth(builder.Configuration);

// Background collection services
builder.Services.AddHostedService<CollectionBackgroundService>();
builder.Services.AddHostedService<PostProcessingBackgroundService>();
builder.Services.AddHostedService<ScheduledCollectionBackgroundService>();
builder.Services.AddHostedService<ReportBackgroundService>();
builder.Services.AddHostedService<ScheduledReportBackgroundService>();
builder.Services.AddHostedService<DataRetentionBackgroundService>();
builder.Services.AddHostedService<TimeSeriesMaintenanceBackgroundService>();
builder.Services.AddHostedService<WebhookRetryBackgroundService>();
builder.Services.AddHostedService<SnapshotRunWatchdogBackgroundService>();
builder.Services.AddHostedService<CredentialValidationBackgroundService>();
builder.Services.AddHostedService<WeeklyDigestBackgroundService>();

// HTTP client factory — used by background services that call external APIs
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

// Data protection — the key ring lives in the database (DataProtectionKeys table), so keys
// survive restarts and are shared by every instance. Data encrypted on one instance (session
// cookies, antiforgery tokens, TOTP secrets) can be decrypted on any other.
builder.Services.AddDataProtection()
    .SetApplicationName("cirrova")
    .PersistKeysToDbContext<CirrovaDbContext>();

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

// Check that the settings the app cannot run without are present (from appsettings,
// environment variables or Key Vault).
var criticalKeys = new[] { "Jwt:SigningKey", "ConnectionStrings:CirrovaDb" };
var missingKeys  = criticalKeys.Where(k => string.IsNullOrWhiteSpace(app.Configuration[k])).ToList();
if (missingKeys.Count > 0)
    app.Logger.LogError("Startup configuration validation failed. Required settings are missing: {MissingKeys}",
        string.Join(", ", missingKeys));
else
    app.Logger.LogInformation("Startup configuration validation passed. All critical keys present.");


// Apply pending EF migrations on startup. On by default so a new install or an upgraded image
// is ready to use; set Cirrova:Database:MigrateOnStartup=false to apply them separately (for
// example with a migration bundle or SQL script) when several instances start at once.
if (app.Configuration.GetValue("Cirrova:Database:MigrateOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CirrovaDbContext>();
    app.Logger.LogInformation("Applying database migrations");
    await db.Database.MigrateAsync();
}

// Load the Microsoft tag-support reference list. Runs in every environment, is idempotent,
// and never overwrites admin overrides.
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

// Health probes for container orchestrators and load balancers. Anonymous; the response is the
// overall status only ("Healthy" / "Unhealthy"), never check details.
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false,
}).AllowAnonymous().DisableRateLimiting();
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready"),
}).AllowAnonymous().DisableRateLimiting();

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
app.MapTenancyEventEndpoints();
app.MapReportEndpoints();
app.MapTagPolicyEndpoints();
app.MapCostEndpoints();
app.MapPlatformEndpoints();
app.MapPublicApiV1Endpoints();
app.MapWebhookEndpoints();
app.MapAlertChannelEndpoints();
app.MapAlertRuleEndpoints();

// The first-run wizard only exists in setup mode; once configured, send stray visits home.
app.MapGet("/first-run/{**rest}", () => Results.Redirect("/")).AllowAnonymous().ExcludeFromDescription();

// Razor Pages
app.MapRazorPages();

app.Run();
