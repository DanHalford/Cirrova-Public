using System.Text.Json.Nodes;
using Cirrova.Infrastructure.Setup;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Cirrova.Infrastructure.Tests;

public sealed class FirstRunSettingsTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "cirrova-tests-" + Guid.NewGuid().ToString("N"));
    private string SettingsPath => Path.Combine(_directory, "data", "cirrova.json");

    public void Dispose()
    {
        if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
    }

    [Fact]
    public void Merge_creates_the_file_and_nests_keys()
    {
        CirrovaSettingsFile.Merge(SettingsPath, new Dictionary<string, string?>
        {
            ["ConnectionStrings:CirrovaDb"] = "Host=db",
            ["Cirrova:Email:Smtp:Host"]     = "smtp.example.com",
        });

        var root = JsonNode.Parse(File.ReadAllText(SettingsPath))!;
        Assert.Equal("Host=db", (string?)root["ConnectionStrings"]!["CirrovaDb"]);
        Assert.Equal("smtp.example.com", (string?)root["Cirrova"]!["Email"]!["Smtp"]!["Host"]);
        Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(SettingsPath)!, "*.tmp"));
    }

    [Fact]
    public void Merge_keeps_other_values_reuses_existing_case_and_removes_nulls()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, """
            {
              // comments are allowed in configuration files
              "jwt": { "signingKey": "old", "Issuer": "cirrova" },
              "Cirrova": { "Email": { "Smtp": { "Password": "secret" } } },
            }
            """);

        CirrovaSettingsFile.Merge(SettingsPath, new Dictionary<string, string?>
        {
            ["Jwt:SigningKey"]              = "new",
            ["Cirrova:Email:Smtp:Password"] = null,
            ["Missing:Section:Key"]         = null,
        });

        var root = JsonNode.Parse(File.ReadAllText(SettingsPath))!.AsObject();
        Assert.Equal("new", (string?)root["jwt"]!["signingKey"]);
        Assert.Equal("cirrova", (string?)root["jwt"]!["Issuer"]);
        Assert.False(root.ContainsKey("Jwt"));
        Assert.False(root["Cirrova"]!["Email"]!["Smtp"]!.AsObject().ContainsKey("Password"));
        Assert.False(root.ContainsKey("Missing"));
    }

    [Fact]
    public void Settings_file_sits_after_json_files_and_before_environment_variables()
    {
        // A unique key, so the unprefixed environment source sees only this test's variable.
        var section = "CirrovaTest" + Guid.NewGuid().ToString("N");
        var overridden = section + ":Overridden";
        var fileOnly   = section + ":FileOnly";
        var variable   = section + "__Overridden";

        CirrovaSettingsFile.Merge(SettingsPath, new Dictionary<string, string?>
        {
            [overridden] = "file",
            [fileOnly]   = "file",
        });

        Environment.SetEnvironmentVariable(variable, "env");
        try
        {
            // Same shape as WebApplication.CreateBuilder: a prefixed environment source before the
            // JSON files, the unprefixed one after them.
            var builder = new ConfigurationBuilder()
                .AddEnvironmentVariables("DOTNET_")
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [overridden] = "appsettings",
                    [fileOnly]   = "appsettings",
                })
                .AddEnvironmentVariables();
            CirrovaSettingsFile.AddTo(builder, SettingsPath);

            var configuration = builder.Build();
            Assert.Equal("env", configuration[overridden]);
            Assert.Equal("file", configuration[fileOnly]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }

    [Fact]
    public void In_a_web_app_builder_the_file_follows_every_json_file_and_precedes_unprefixed_environment_variables()
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder();
        CirrovaSettingsFile.AddTo(builder.Configuration, SettingsPath);

        var sources = ((IConfigurationBuilder)builder.Configuration).Sources;
        var index = sources.Select((s, i) => (s, i))
            .Single(x => x.s is Microsoft.Extensions.Configuration.Json.JsonConfigurationSource { Path: "cirrova.json" }).i;

        Assert.All(sources.Take(index), s => Assert.False(
            s is Microsoft.Extensions.Configuration.EnvironmentVariables.EnvironmentVariablesConfigurationSource { Prefix: null or "" }));
        Assert.DoesNotContain(sources.Skip(index + 1), s => s is Microsoft.Extensions.Configuration.Json.JsonConfigurationSource);
        Assert.IsType<Microsoft.Extensions.Configuration.EnvironmentVariables.EnvironmentVariablesConfigurationSource>(sources[index + 1]);
    }

    [Fact]
    public void A_missing_settings_file_is_ignored()
    {
        var builder = new ConfigurationBuilder();
        CirrovaSettingsFile.AddTo(builder, SettingsPath);
        Assert.Null(builder.Build()["ConnectionStrings:CirrovaDb"]);
    }

    [Theory]
    [InlineData(null, null, false)]
    [InlineData("", "", false)]
    [InlineData("Host=db", null, true)]
    [InlineData(null, "https://vault.example.net/", true)]
    public void Database_is_configured_by_a_connection_string_or_key_vault(string? connectionString, string? keyVault, bool expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:CirrovaDb"] = connectionString,
                ["KeyVaultUri"]                 = keyVault,
            })
            .Build();

        Assert.Equal(expected, CirrovaSettingsFile.IsDatabaseConfigured(configuration));
    }

    [Fact]
    public void ResolvePath_defaults_under_the_app_directory_and_honours_an_override()
    {
        var baseDirectory = Path.Combine(_directory, "app");
        Assert.Equal(Path.Combine(baseDirectory, "data", "cirrova.json"), CirrovaSettingsFile.ResolvePath(null, baseDirectory));

        var custom = Path.Combine(_directory, "etc", "cirrova.json");
        Assert.Equal(custom, CirrovaSettingsFile.ResolvePath(custom, baseDirectory));
    }

    [Fact]
    public void GenerateSecret_is_64_characters_and_random()
    {
        var a = CirrovaSettingsFile.GenerateSecret();
        Assert.Equal(64, a.Length);
        Assert.NotEqual(a, CirrovaSettingsFile.GenerateSecret());
    }

    [Fact]
    public void Connection_string_quotes_awkward_passwords()
    {
        const string password = "p;a=s's\"word ";
        var details = new DatabaseConnectionDetails(" db.example.com ", 6543, "cirrova", "cirrova", password, "verify-full");

        var parsed = new NpgsqlConnectionStringBuilder(details.ToConnectionString());
        Assert.Equal("db.example.com", parsed.Host);
        Assert.Equal(6543, parsed.Port);
        Assert.Equal("cirrova", parsed.Database);
        Assert.Equal(password, parsed.Password);
        Assert.Equal(SslMode.VerifyFull, parsed.SslMode);
    }

    [Theory]
    [InlineData("", 5432, "cirrova", "cirrova")]
    [InlineData("db", 0, "cirrova", "cirrova")]
    [InlineData("db", 5432, " ", "cirrova")]
    [InlineData("db", 5432, "cirrova", "")]
    public void Validate_rejects_incomplete_details(string host, int port, string database, string username) =>
        Assert.NotNull(new DatabaseConnectionDetails(host, port, database, username, null, null).Validate());

    [Theory]
    [InlineData(null, SslMode.Prefer)]
    [InlineData("nonsense", SslMode.Prefer)]
    [InlineData("disable", SslMode.Disable)]
    [InlineData("Require", SslMode.Require)]
    [InlineData("verify-full", SslMode.VerifyFull)]
    public void ParseSslMode_accepts_names_and_defaults_to_prefer(string? value, SslMode expected) =>
        Assert.Equal(expected, DatabaseConnectionDetails.ParseSslMode(value));

    [Fact]
    public void QuoteIdentifier_doubles_embedded_quotes() =>
        Assert.Equal("\"we\"\"ird\"", DatabaseConnectionCheck.QuoteIdentifier("we\"ird"));
}
