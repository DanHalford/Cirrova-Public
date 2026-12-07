using Cirrova.Api.Endpoints;
using Cirrova.Infrastructure.Setup;

namespace Cirrova.Api.FirstRun;

public sealed record FirstRunDatabaseRequest(
    string? Host, int? Port, string? Database, string? Username, string? Password, string? SslMode,
    bool CreateDatabase = false)
{
    internal DatabaseConnectionDetails ToDetails() =>
        new(Host ?? "", Port ?? 5432, Database ?? "", Username ?? "", Password, SslMode);
}

public sealed record FirstRunSmtpRequest(string? Host, int? Port, string? Username, string? Password, string? Security);

public sealed record FirstRunCompleteRequest(FirstRunDatabaseRequest? Database, string? AppUrl, FirstRunSmtpRequest? Smtp);

/// <summary>
/// The first-run wizard's API. Only mapped by <see cref="FirstRunHost"/> (setup mode), never by the
/// full app. Everything except the status call needs the setup code in the
/// <c>X-Setup-Token</c> header: it is printed to the console at start-up, or is
/// <c>Cirrova:Setup:Token</c> when that is configured.
/// </summary>
internal static class FirstRunEndpoints
{
    public const string TokenHeader = "X-Setup-Token";

    public static void MapFirstRunEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/first-run");

        // GET /api/first-run/status
        // Where the setup code comes from, and default connection values (Cirrova:FirstRun:Database:*)
        // that a deployment such as Docker Compose can preset. Holds no secrets.
        group.MapGet("/status", (FirstRunState state, IConfiguration configuration) =>
        {
            var defaults = configuration.GetSection("Cirrova:FirstRun:Database");
            return Results.Ok(new
            {
                tokenSource = state.TokenFromConfiguration ? "configuration" : "console",
                // Set by the .NET container images; the wizard warns that localhost is this container.
                inContainer = string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase),
                database = new
                {
                    host     = defaults["Host"] ?? "localhost",
                    port     = int.TryParse(defaults["Port"], out var port) ? port : 5432,
                    database = defaults["Database"] ?? "cirrova",
                    username = defaults["Username"] ?? "cirrova",
                    sslMode  = defaults["SslMode"] ?? "Prefer",
                },
            });
        });

        // POST /api/first-run/verify — checks the setup code only.
        group.MapPost("/verify", (HttpContext context, FirstRunState state) =>
            Authorised(context, state) ? Results.NoContent() : Forbidden());

        // POST /api/first-run/database/test
        group.MapPost("/database/test", async (FirstRunDatabaseRequest body, HttpContext context, FirstRunState state, CancellationToken ct) =>
        {
            if (!Authorised(context, state)) return Forbidden();
            return Results.Ok(await DatabaseConnectionCheck.RunAsync(body.ToDetails(), body.CreateDatabase, ct));
        });

        // POST /api/first-run/smtp/test — connects and signs in; sends nothing.
        group.MapPost("/smtp/test", async (FirstRunSmtpRequest body, HttpContext context, FirstRunState state, CancellationToken ct) =>
        {
            if (!Authorised(context, state)) return Forbidden();
            var error = await SmtpConnectionCheck.RunAsync(body.Host ?? "", body.Port ?? 587, body.Username, body.Password, body.Security, ct);
            return Results.Ok(new { success = error is null, error });
        });

        // POST /api/first-run/complete
        // Re-checks the database (creating it if asked), saves the settings and stops setup mode so
        // the full app starts. The browser then waits for /api/auth/setup to answer.
        group.MapPost("/complete", async (
            FirstRunCompleteRequest body,
            HttpContext context,
            FirstRunState state,
            IConfiguration configuration,
            IHostApplicationLifetime lifetime,
            ILoggerFactory loggerFactory,
            CancellationToken ct) =>
        {
            if (!Authorised(context, state)) return Forbidden();
            if (body.Database is null) return BadRequest("Database details are required.");

            if (!TryNormaliseAppUrl(body.AppUrl, out var appUrl))
                return BadRequest("The address must be a full http:// or https:// URL, for example https://cirrova.example.com.");

            var smtp = body.Smtp is { Host: { } smtpHost } && !string.IsNullOrWhiteSpace(smtpHost) ? body.Smtp : null;
            if (smtp is not null && smtp.Port is < 1 or > 65535)
                return BadRequest("The SMTP port must be between 1 and 65535.");

            var details = body.Database.ToDetails();
            var check = await DatabaseConnectionCheck.RunAsync(details, body.Database.CreateDatabase, ct);
            if (!check.Success)
                return Results.Json(new { error = check.Error ?? "The database check failed.", check }, statusCode: StatusCodes.Status400BadRequest);

            if (!state.TryComplete())
                return Results.Json(new { error = "Setup has already been completed." }, statusCode: StatusCodes.Status409Conflict);

            var values = new Dictionary<string, string?>
            {
                [CirrovaSettingsFile.ConnectionStringKey] = details.ToConnectionString(),
                ["Cirrova:Platform:AppUrl"]              = appUrl,
            };

            if (string.IsNullOrWhiteSpace(configuration[CirrovaSettingsFile.JwtSigningKeyKey]))
                values[CirrovaSettingsFile.JwtSigningKeyKey] = CirrovaSettingsFile.GenerateSecret();

            // Keep requiring the same code on /setup (organisation and owner), so nobody else can
            // claim the install in the moment between the full app starting and the owner signing up.
            if (!state.TokenFromConfiguration)
                values[AuthEndpoints.SetupTokenKey] = state.Token;

            if (smtp is not null)
            {
                values["Cirrova:Email:Smtp:Host"]     = smtp.Host!.Trim();
                values["Cirrova:Email:Smtp:Port"]     = (smtp.Port ?? 587).ToString(System.Globalization.CultureInfo.InvariantCulture);
                values["Cirrova:Email:Smtp:Username"] = string.IsNullOrWhiteSpace(smtp.Username) ? null : smtp.Username.Trim();
                values["Cirrova:Email:Smtp:Password"] = string.IsNullOrEmpty(smtp.Password) ? null : smtp.Password;
                values["Cirrova:Email:Smtp:Security"] = string.IsNullOrWhiteSpace(smtp.Security) ? "Auto" : smtp.Security.Trim();
            }

            var logger = loggerFactory.CreateLogger("Cirrova.FirstRun");
            try
            {
                CirrovaSettingsFile.Merge(state.SettingsPath, values);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                state.ResetCompletion();
                logger.LogError(ex, "Could not write the settings file {Path}", state.SettingsPath);
                return Results.Json(new { error = $"Could not save the settings to {state.SettingsPath}: {ex.Message}" },
                    statusCode: StatusCodes.Status500InternalServerError);
            }

            logger.LogInformation("First-run settings saved to {Path}; starting Cirrova", state.SettingsPath);

            // Stop once the response has gone, so the browser gets it.
            context.Response.OnCompleted(() =>
            {
                _ = Task.Run(async () =>
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(250));
                    lifetime.StopApplication();
                });
                return Task.CompletedTask;
            });

            return Results.Ok(new
            {
                settingsFile    = state.SettingsPath,
                databaseCreated = check.DatabaseCreated,
                existingInstall = check.ExistingInstall,
            });
        });
    }

    private static bool Authorised(HttpContext context, FirstRunState state) =>
        state.Matches(context.Request.Headers[TokenHeader].ToString());

    private static IResult Forbidden() =>
        Results.Json(new { error = "The setup code is missing or incorrect." }, statusCode: StatusCodes.Status403Forbidden);

    private static IResult BadRequest(string error) =>
        Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);

    internal static bool TryNormaliseAppUrl(string? value, out string appUrl)
    {
        appUrl = string.Empty;
        if (!Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        appUrl = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
        return true;
    }
}
