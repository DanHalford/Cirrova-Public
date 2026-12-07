using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cirrova.Infrastructure.Data;

/// <summary>
/// Design-time factory used by EF Core tooling (migrations, scaffolding) when no
/// runtime host is available.  Not used at application runtime.
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<CirrovaDbContext>
{
    private const string DesignTimeConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=Cirrova;Trusted_Connection=true;MultipleActiveResultSets=true";

    /// <inheritdoc />
    public CirrovaDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<CirrovaDbContext>();
        optionsBuilder.UseSqlServer(DesignTimeConnectionString);
        return new CirrovaDbContext(optionsBuilder.Options);
    }
}
