using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Cirrova.Infrastructure.Tests;

/// <summary>Guards against model changes that were not captured in a migration. No database is needed.</summary>
public class MigrationTests
{
    [Fact]
    public void Model_matches_the_latest_migration()
    {
        using var db = new CirrovaDbContext(new DbContextOptionsBuilder<CirrovaDbContext>()
            .UseNpgsql("Host=localhost;Database=cirrova;Username=cirrova;Password=cirrova")
            .Options);

        Assert.True(db.Database.GetMigrations().Any(), "No migrations found.");
        Assert.False(db.Database.HasPendingModelChanges(),
            "The model has changes that no migration captures. Generate a migration.");
    }
}
