using System.Security.Cryptography;
using System.Text;
using Cirrova.Api.Endpoints;
using Cirrova.Api.Middleware;
using Cirrova.Infrastructure.Setup;

namespace Cirrova.Api.FirstRun;

/// <summary>
/// Setup mode. When the install has no database configured, <see cref="EnsureConfiguredAsync"/>
/// runs a minimal web app on the normal port that serves only the first-run wizard
/// (<c>/first-run/</c>). The wizard saves its settings to <see cref="CirrovaSettingsFile"/> and
/// stops this app; Program then starts the full app in the same process, which applies the
/// database migrations and hands over to <c>/setup</c> for the organisation and owner account.
/// </summary>
internal static class FirstRunHost
{
    /// <returns>
    /// True when the database is configured (already, or by the wizard just now); false when the
    /// process was asked to stop before setup finished.
    /// </returns>
    public static async Task<bool> EnsureConfiguredAsync(string[] args, string settingsPath)
    {
        var builder = WebApplication.CreateBuilder(args);
        CirrovaSettingsFile.AddTo(builder.Configuration, settingsPath);
        if (CirrovaSettingsFile.IsDatabaseConfigured(builder.Configuration))
            return true;

        var configuredToken = builder.Configuration[AuthEndpoints.SetupTokenKey];
        var state = string.IsNullOrWhiteSpace(configuredToken)
            ? new FirstRunState(settingsPath, FirstRunState.GenerateCode(), tokenFromConfiguration: false)
            : new FirstRunState(settingsPath, configuredToken, tokenFromConfiguration: true);

        builder.Services.AddSingleton(state);
        builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

        var app = builder.Build();

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseStaticFiles();

        // The wizard page. Mapped explicitly: the fallback below would otherwise take this
        // extension-less path before the static-file middleware sees it.
        // Routing ignores the trailing slash, so one route serves both forms.
        app.MapGet("/first-run/", (HttpContext context, IWebHostEnvironment environment) =>
        {
            if (!context.Request.Path.Value!.EndsWith('/')) return Results.Redirect("/first-run/");
            var page = environment.WebRootFileProvider.GetFileInfo("first-run/index.html");
            if (!page.Exists) return Results.Problem("The first-run page is missing from wwwroot.");
            context.Response.Headers.CacheControl = "no-store";
            return Results.Stream(page.CreateReadStream(), "text/html; charset=utf-8");
        });

        app.MapFirstRunEndpoints();

        // Probes answer during setup too: the process is up, but not ready to serve.
        app.MapGet("/health/live",  () => Results.Text("Healthy"));
        app.MapGet("/health/ready", () => Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable));

        // Everything else leads to the wizard; API calls get a plain 404.
        app.MapFallback(context =>
        {
            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return context.Response.WriteAsJsonAsync(new { error = "Cirrova is in first-run setup." });
            }
            context.Response.Redirect("/first-run/");
            return Task.CompletedTask;
        });

        app.Lifetime.ApplicationStarted.Register(() => PrintBanner(app, state));

        await app.RunAsync();
        return state.IsCompleted;
    }

    private static void PrintBanner(WebApplication app, FirstRunState state)
    {
        // Kestrel reports wildcard bindings (http://[::]:8467, http://+:8467); show a browsable address.
        var urls = string.Join(", ", app.Urls
            .Select(u => System.Text.RegularExpressions.Regex.Replace(u, @"//(\[::\]|0\.0\.0\.0|\+|\*)(?=[:/]|$)", "//localhost"))
            .Select(u => u.TrimEnd('/') + "/first-run/")
            .Distinct());
        var lines = new List<string>
        {
            "Cirrova has no database configured and is running first-run setup.",
            $"Open {urls} in a browser to configure it.",
        };
        lines.Add(state.TokenFromConfiguration
            ? "Enter the value of Cirrova:Setup:Token when the wizard asks for the setup code."
            : $"Setup code: {state.Token}");

        var width = lines.Max(l => l.Length) + 4;
        var border = new string('=', width);
        var text = new StringBuilder().AppendLine().AppendLine(border);
        foreach (var line in lines) text.AppendLine("  " + line);
        text.AppendLine(border);

        // Straight to the console (docker logs), whatever the logging configuration.
        Console.WriteLine(text.ToString());
    }
}

/// <summary>The setup code and whether the wizard has finished.</summary>
internal sealed class FirstRunState(string settingsPath, string token, bool tokenFromConfiguration)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // no 0/O, 1/I
    private int _completed;

    public string SettingsPath { get; } = settingsPath;
    public string Token { get; } = tokenFromConfiguration ? token : Canonicalise(token);
    public bool TokenFromConfiguration { get; } = tokenFromConfiguration;
    public bool IsCompleted => Volatile.Read(ref _completed) == 1;

    /// <summary>Marks setup finished; false when another request already did.</summary>
    public bool TryComplete() => Interlocked.CompareExchange(ref _completed, 1, 0) == 0;

    /// <summary>Undoes <see cref="TryComplete"/> when saving the settings failed.</summary>
    public void ResetCompletion() => Volatile.Write(ref _completed, 0);

    public bool Matches(string? supplied)
    {
        if (string.IsNullOrEmpty(supplied)) return false;
        var candidate = TokenFromConfiguration ? supplied : Canonicalise(supplied);
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Token), Encoding.UTF8.GetBytes(candidate));
    }

    /// <summary>A 12-character code (about 60 bits) shown as XXXX-XXXX-XXXX.</summary>
    public static string GenerateCode()
    {
        var chars = new char[12];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        return Canonicalise(new string(chars));
    }

    /// <summary>Upper case, separators dropped, regrouped in fours: "abcd efgh-jkmn" → "ABCD-EFGH-JKMN".</summary>
    public static string Canonicalise(string code)
    {
        var plain = new string(code.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
        return string.Join('-', plain.Chunk(4).Select(c => new string(c)));
    }
}
