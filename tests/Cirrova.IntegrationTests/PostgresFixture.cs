using Cirrova.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Cirrova.IntegrationTests;

/// <summary>
/// One PostgreSQL + TimescaleDB container shared by every test in the "Postgres" collection.
/// The schema is built by applying the EF migrations, as the app does on start-up, so the tests
/// also prove the migrations apply cleanly to an empty database.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    public const string Image = "timescale/timescaledb:latest-pg17";

    public static bool Enabled =>
        Environment.GetEnvironmentVariable("CIRROVA_INTEGRATION_TESTS") is "1" or "true";

    private PostgreSqlContainer? _container;

    public string ConnectionString =>
        _container?.GetConnectionString() ?? throw new InvalidOperationException("Integration tests are not enabled.");

    public CirrovaDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<CirrovaDbContext>().UseNpgsql(ConnectionString).Options);

    public async Task InitializeAsync()
    {
        if (!Enabled) return;

        _container = new PostgreSqlBuilder(Image)
            .WithDatabase("cirrova")
            .WithUsername("cirrova")
            .WithPassword("cirrova")
            .Build();
        await _container.StartAsync();

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null)
            await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "Postgres";
}

/// <summary>A test that needs Docker; skipped unless <c>CIRROVA_INTEGRATION_TESTS=1</c>.</summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public IntegrationFactAttribute()
    {
        if (!PostgresFixture.Enabled)
            Skip = "Set CIRROVA_INTEGRATION_TESTS=1 (requires Docker) to run integration tests.";
    }
}
