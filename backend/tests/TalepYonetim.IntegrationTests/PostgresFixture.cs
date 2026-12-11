using Npgsql;
using Testcontainers.PostgreSql;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// One PostgreSQL container per test class; every test gets a fresh database in it, so no run or test
/// sees another's data (docs/testing.md, Resource hygiene 5). The container is disposed with the class;
/// Testcontainers' reaper removes it after a killed run.
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async ValueTask InitializeAsync() => await _container.StartAsync();

    public async ValueTask DisposeAsync() => await _container.DisposeAsync();

    public async Task<string> CreateDatabaseAsync()
    {
        var name = "t_" + Guid.NewGuid().ToString("N");
        await using var connection = new NpgsqlConnection(_container.GetConnectionString());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{name}\"", connection);
        await command.ExecuteNonQueryAsync();
        // Timeout: the API host's first connection to the test database can take longer than Npgsql's 15 s while
        // about 35 test classes start their containers at once; the API's startup migration then failed (plan 0010,
        // A-3; review round 2 M-1). Such a failure now fails the host's start with the cause (StartupFailureGuard, spec 0014).
        return new NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = name, Timeout = 60 }.ConnectionString;
    }
}
