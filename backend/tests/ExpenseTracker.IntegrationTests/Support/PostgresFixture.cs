using ExpenseTracker.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace ExpenseTracker.IntegrationTests.Support;

[CollectionDefinition(Name)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Name = "postgres";
}

/// <summary>
/// One real PostgreSQL per test run (D-15: constraints, unique violations and locks must behave like production).
/// Set EXPENSE_TRACKER_TEST_DB to a server connection string to use an existing server (CI service container)
/// instead of starting a container. Every test class gets its own freshly migrated database.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;
    private string _adminConnection = "";

    public async Task InitializeAsync()
    {
        var external = Environment.GetEnvironmentVariable("EXPENSE_TRACKER_TEST_DB");
        if (!string.IsNullOrWhiteSpace(external)) { _adminConnection = external; return; }

        Environment.SetEnvironmentVariable("TESTCONTAINERS_RYUK_DISABLED", "true");
#pragma warning disable CS0618
        _container = new PostgreSqlBuilder().WithImage("postgres:17-alpine").Build();
#pragma warning restore CS0618
        await _container.StartAsync();
        _adminConnection = _container.GetConnectionString();
    }

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }

    public async Task<string> CreateDatabaseAsync()
    {
        var name = "t_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(_adminConnection))
        {
            await admin.OpenAsync();
            await using var cmd = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", admin);
            await cmd.ExecuteNonQueryAsync();
        }
        var connection = new NpgsqlConnectionStringBuilder(_adminConnection) { Database = name, MaxPoolSize = 5 }.ConnectionString;

        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync(); // the real migrations, so the schema under test is the shipped schema
        return connection;
    }
}
