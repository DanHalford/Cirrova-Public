using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cirrova.Infrastructure.Data;

/// <summary>
/// Design-time factory used by EF Core tooling (migrations, scaffolding) when no
/// runtime host is available.  Not used at application runtime.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CirrovaDbContext>
{
    // Generating a migration does not connect, so this only needs to be well-formed. Set
    // CIRROVA_DESIGN_CONNECTION to run `dotnet ef database update` against a real server.
    private const string DefaultDesignTimeConnectionString =
        "Host=localhost;Port=5432;Database=cirrova;Username=cirrova;Password=cirrova";

    /// <inheritdoc />
    public CirrovaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("CIRROVA_DESIGN_CONNECTION");
        var optionsBuilder = new DbContextOptionsBuilder<CirrovaDbContext>();
        optionsBuilder.UseNpgsql(string.IsNullOrWhiteSpace(connectionString)
            ? DefaultDesignTimeConnectionString
            : connectionString);
        return new CirrovaDbContext(optionsBuilder.Options);
    }
}
