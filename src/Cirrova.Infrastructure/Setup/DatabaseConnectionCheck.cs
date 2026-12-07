using Npgsql;

namespace Cirrova.Infrastructure.Setup;

/// <summary>The PostgreSQL connection details the first-run wizard collects.</summary>
public sealed record DatabaseConnectionDetails(
    string Host,
    int Port,
    string Database,
    string Username,
    string? Password,
    string? SslMode)
{
    /// <summary>
    /// Builds the connection string. The builder quotes values, so passwords containing
    /// <c>;</c>, <c>=</c> or quotes are safe.
    /// </summary>
    public string ToConnectionString() => Builder(Database).ConnectionString;

    internal NpgsqlConnectionStringBuilder Builder(string database) => new()
    {
        Host     = Host.Trim(),
        Port     = Port,
        Database = database,
        Username = Username.Trim(),
        Password = string.IsNullOrEmpty(Password) ? null : Password,
        SslMode  = ParseSslMode(SslMode),
        Timeout  = 10,
    };

    /// <summary>A problem with the values themselves, before any connection is tried; null when they are usable.</summary>
    public string? Validate()
    {
        if (string.IsNullOrWhiteSpace(Host))     return "Enter the database server's host name.";
        if (Port is < 1 or > 65535)              return "The port must be between 1 and 65535.";
        if (string.IsNullOrWhiteSpace(Database)) return "Enter the database name.";
        if (Database.Length > 63)                return "PostgreSQL database names are at most 63 characters.";
        if (string.IsNullOrWhiteSpace(Username)) return "Enter the database user name.";
        return null;
    }

    public static Npgsql.SslMode ParseSslMode(string? value) =>
        Enum.TryParse<Npgsql.SslMode>(value?.Replace("-", ""), ignoreCase: true, out var mode) ? mode : Npgsql.SslMode.Prefer;
}

/// <summary>What <see cref="DatabaseConnectionCheck.RunAsync"/> found.</summary>
public sealed record DatabaseCheckResult(
    bool Success,
    string? Error = null,
    bool DatabaseMissing = false,
    bool DatabaseCreated = false,
    string? ServerVersion = null,
    bool TimescaleAvailable = false,
    bool TimescaleInstalled = false,
    bool ExistingInstall = false,
    bool CanCreateTables = false);

/// <summary>Connects with the wizard's details and reports what the app will find there.</summary>
public static class DatabaseConnectionCheck
{
    private const string InvalidCatalogName = "3D000";

    /// <param name="details">Where to connect.</param>
    /// <param name="createIfMissing">
    /// Create the database when it does not exist (connecting to the <c>postgres</c> maintenance
    /// database to do so; the user needs the CREATEDB privilege).
    /// </param>
    public static async Task<DatabaseCheckResult> RunAsync(
        DatabaseConnectionDetails details, bool createIfMissing, CancellationToken ct)
    {
        var invalid = details.Validate();
        if (invalid is not null) return new DatabaseCheckResult(false, invalid);

        var created = false;
        try
        {
            await using var connection = new NpgsqlConnection(details.ToConnectionString());
            try
            {
                await connection.OpenAsync(ct);
            }
            catch (PostgresException ex) when (ex.SqlState == InvalidCatalogName)
            {
                if (!createIfMissing)
                    return new DatabaseCheckResult(false, $"The server is reachable, but database \"{details.Database}\" does not exist.", DatabaseMissing: true);

                await CreateDatabaseAsync(details, ct);
                created = true;
                await connection.OpenAsync(ct);
            }

            return await InspectAsync(connection, created, ct);
        }
        catch (PostgresException ex)
        {
            return new DatabaseCheckResult(false, Describe(ex), DatabaseCreated: created);
        }
        catch (NpgsqlException ex)
        {
            var message = ex.InnerException is { } inner ? $"{ex.Message} ({inner.Message})" : ex.Message;
            return new DatabaseCheckResult(false, $"Could not connect: {message}", DatabaseCreated: created);
        }
        catch (Exception ex) when (ex is TimeoutException or System.Net.Sockets.SocketException or ArgumentException)
        {
            return new DatabaseCheckResult(false, $"Could not connect: {ex.Message}", DatabaseCreated: created);
        }
    }

    private static async Task CreateDatabaseAsync(DatabaseConnectionDetails details, CancellationToken ct)
    {
        await using var maintenance = new NpgsqlConnection(details.Builder("postgres").ConnectionString);
        await maintenance.OpenAsync(ct);
        // Identifiers cannot be parameters; QuoteIdentifier doubles any embedded quote.
        await using var command = new NpgsqlCommand($"CREATE DATABASE {QuoteIdentifier(details.Database)}", maintenance);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<DatabaseCheckResult> InspectAsync(NpgsqlConnection connection, bool created, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(
            """
            SELECT current_setting('server_version'),
                   EXISTS (SELECT 1 FROM pg_available_extensions WHERE name = 'timescaledb'),
                   EXISTS (SELECT 1 FROM pg_extension WHERE extname = 'timescaledb'),
                   to_regclass('public."__EFMigrationsHistory"') IS NOT NULL,
                   has_schema_privilege(current_user, 'public', 'CREATE')
            """, connection);

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        var canCreate = reader.GetBoolean(4);
        return new DatabaseCheckResult(
            Success:            canCreate,
            Error:              canCreate ? null : "Connected, but this user cannot create tables in the public schema. Make the user the database owner, or grant it CREATE on schema public.",
            DatabaseCreated:    created,
            ServerVersion:      reader.GetString(0),
            TimescaleAvailable: reader.GetBoolean(1),
            TimescaleInstalled: reader.GetBoolean(2),
            ExistingInstall:    reader.GetBoolean(3),
            CanCreateTables:    canCreate);
    }

    public static string QuoteIdentifier(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    private static string Describe(PostgresException ex) => ex.SqlState switch
    {
        "28P01" or "28000" => "The server rejected the user name or password.",
        "42501"            => $"Permission denied: {ex.MessageText}",
        InvalidCatalogName => $"Database does not exist: {ex.MessageText}",
        _                  => $"PostgreSQL error {ex.SqlState}: {ex.MessageText}",
    };
}
