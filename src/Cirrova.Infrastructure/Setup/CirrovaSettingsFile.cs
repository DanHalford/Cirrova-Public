using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;

namespace Cirrova.Infrastructure.Setup;

/// <summary>
/// The install's own writable settings file (<c>data/cirrova.json</c> by default). The first-run
/// wizard writes the database connection and the other values it collects here, and the app adds
/// the file to its configuration after <c>appsettings*.json</c> but before environment variables,
/// so an environment variable still overrides anything in it.
/// </summary>
public static class CirrovaSettingsFile
{
    /// <summary>Environment variable that overrides the file's location.</summary>
    public const string PathVariable = "CIRROVA_SETTINGS_FILE";

    /// <summary>Default location, relative to the app directory (in the container: <c>/app/data</c>, a volume).</summary>
    public const string DefaultRelativePath = "data/cirrova.json";

    public const string ConnectionStringKey = "ConnectionStrings:CirrovaDb";
    public const string JwtSigningKeyKey    = "Jwt:SigningKey";

    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>The file's absolute path, from <see cref="PathVariable"/> or the default.</summary>
    public static string ResolvePath() =>
        ResolvePath(Environment.GetEnvironmentVariable(PathVariable), AppContext.BaseDirectory);

    public static string ResolvePath(string? overridePath, string baseDirectory) =>
        Path.GetFullPath(string.IsNullOrWhiteSpace(overridePath) ? DefaultRelativePath : overridePath.Trim(), baseDirectory);

    /// <summary>
    /// Adds the file (optional; it need not exist yet) to <paramref name="builder"/>, just before the
    /// last unprefixed environment-variable source, or last when there is none.
    /// </summary>
    /// <remarks>
    /// <c>WebApplication.CreateBuilder</c> also adds <c>DOTNET_</c>- and <c>ASPNETCORE_</c>-prefixed
    /// environment-variable sources ahead of <c>appsettings.json</c>. Inserting before one of those
    /// would let <c>appsettings.json</c> override the file, so only the unprefixed source counts.
    /// </remarks>
    public static void AddTo(IConfigurationBuilder builder, string path)
    {
        var source = new JsonConfigurationSource
        {
            Path           = Path.GetFileName(path),
            Optional       = true,
            ReloadOnChange = false,
        };
        // A provider rooted at the folder rather than at the content root, so an absolute path
        // anywhere works. The folder may not exist yet; the provider then finds no file.
        var directory = Path.GetDirectoryName(path)!;
        source.FileProvider = Directory.Exists(directory)
            ? new PhysicalFileProvider(directory)
            : new NullFileProvider();

        var index = -1;
        for (var i = builder.Sources.Count - 1; i >= 0; i--)
        {
            if (builder.Sources[i] is EnvironmentVariablesConfigurationSource { Prefix: null or "" }) { index = i; break; }
        }

        if (index < 0) builder.Sources.Add(source);
        else builder.Sources.Insert(index, source);
    }

    /// <summary>
    /// Writes <paramref name="values"/> (configuration keys such as <c>Jwt:SigningKey</c>) into the
    /// file, keeping every other value already there. A null value removes the key. The file is
    /// replaced atomically and, on Linux and macOS, readable by the app's user only.
    /// </summary>
    public static void Merge(string path, IReadOnlyDictionary<string, string?> values)
    {
        JsonObject root;
        if (File.Exists(path))
        {
            var text = File.ReadAllText(path);
            root = string.IsNullOrWhiteSpace(text)
                ? new JsonObject()
                : JsonNode.Parse(text, documentOptions: new JsonDocumentOptions
                  {
                      CommentHandling     = JsonCommentHandling.Skip,
                      AllowTrailingCommas = true,
                  }) as JsonObject
                  ?? throw new InvalidDataException($"{path} does not contain a JSON object.");
        }
        else
        {
            root = new JsonObject();
        }

        foreach (var (key, value) in values)
            Set(root, key.Split(':', StringSplitOptions.RemoveEmptyEntries), value);

        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);

        var temp = Path.Combine(directory, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            if (OperatingSystem.IsWindows())
            {
                File.WriteAllText(temp, root.ToJsonString(WriteOptions));
            }
            else
            {
                // Created with mode 600 from the start, so the secrets are never briefly world-readable.
                using var stream = new FileStream(temp, new FileStreamOptions
                {
                    Mode            = FileMode.CreateNew,
                    Access          = FileAccess.Write,
                    UnixCreateMode  = UnixFileMode.UserRead | UnixFileMode.UserWrite,
                });
                using var writer = new StreamWriter(stream);
                writer.Write(root.ToJsonString(WriteOptions));
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }

    private static void Set(JsonObject node, string[] segments, string? value)
    {
        for (var i = 0; i < segments.Length - 1; i++)
        {
            var key = FindKey(node, segments[i]) ?? segments[i];
            if (node[key] is not JsonObject child)
            {
                if (value is null) return; // nothing to remove
                child = new JsonObject();
                node[key] = child;
            }
            node = child;
        }

        var last = FindKey(node, segments[^1]);
        if (value is null)
        {
            if (last is not null) node.Remove(last);
        }
        else
        {
            node[last ?? segments[^1]] = value;
        }
    }

    // Configuration keys are case-insensitive: reuse an existing property whatever its case.
    private static string? FindKey(JsonObject node, string segment) =>
        node.Select(p => p.Key).FirstOrDefault(k => string.Equals(k, segment, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Whether the app knows where its database is: a connection string is set, or Key Vault is
    /// configured (and is expected to supply it). When false the app starts the first-run wizard.
    /// </summary>
    public static bool IsDatabaseConfigured(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration[ConnectionStringKey]) ||
        !string.IsNullOrWhiteSpace(configuration["KeyVaultUri"]);

    /// <summary>A random secret, base64-encoded (48 bytes gives 64 characters).</summary>
    public static string GenerateSecret(int bytes = 48) => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
}
