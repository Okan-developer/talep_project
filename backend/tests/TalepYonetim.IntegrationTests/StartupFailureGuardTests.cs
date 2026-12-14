using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0014, AC-1 / AC-2: a test host whose startup migration or demo seed fails fails at start, with the
/// original exception — never later with "relation ... does not exist". Each test breaks the startup on purpose.
/// </summary>
[Trait("Category", "Integration")]
public sealed class StartupFailureGuardTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    /// <summary>A database nobody listens on; the short timeout keeps the failing start quick.</summary>
    public const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Database=nowhere;Username=nobody;Password=secret-pw;Timeout=2";

    [Fact]
    public async Task UnreachableDatabase_FailsHostStartWithTheCause()
    {
        await using var host = new AuthTestHost(UnreachableDatabase);

        var failure = Should.Throw<StartupDatabaseFailureException>(() => host.CreateHttpsClient());

        AssertCarriesTheCause<NpgsqlException>(failure);
    }

    [Fact]
    public async Task LastModuleMigrationFails_FailsHostStartWithTheCause()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        // The Audit module migrates last; a table already in its place fails its first migration (42P07)
        // after Identity, Catalog and Requests have migrated.
        await ExecuteAsync(connectionString, "CREATE SCHEMA audit; CREATE TABLE audit.audit_log (id integer)");
        await using var host = new AuthTestHost(connectionString);

        var failure = Should.Throw<StartupDatabaseFailureException>(() => host.CreateHttpsClient());

        AssertCarriesTheCause<PostgresException>(failure).SqlState.ShouldBe(PostgresErrorCodes.DuplicateTable);
        (await SchemasAsync(connectionString)).ShouldContain(s => s == "identity" || s == "catalog" || s == "requests", 3);
    }

    [Fact]
    public async Task DemoSeedFails_FailsHostStartWithTheCause()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(
            connectionString, "Development", testServices: services => services.AddScoped<IUserValidator<AppUser>, RefusingUserValidator>());

        var failure = Should.Throw<StartupDatabaseFailureException>(() => host.CreateHttpsClient());

        AssertCarriesTheCause<InvalidOperationException>(failure).Message.ShouldContain("Demo user seed failed");
        (await SchemasAsync(connectionString)).ShouldContain(s => s == "identity" || s == "catalog" || s == "requests" || s == "audit", 4);
    }

    /// <summary>The failure names the cause's type and message in its own message and carries it as the inner exception.</summary>
    public static TCause AssertCarriesTheCause<TCause>(StartupDatabaseFailureException failure) where TCause : Exception
    {
        var cause = failure.InnerException.ShouldBeAssignableTo<TCause>()!;
        failure.Message.ShouldContain(cause.GetType().FullName!);
        failure.Message.ShouldContain(cause.Message);
        failure.Message.ShouldNotContain("does not exist");
        return cause;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> SchemasAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT schema_name FROM information_schema.schemata", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var schemas = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            schemas.Add(reader.GetString(0));
        }

        return schemas;
    }

    private sealed class RefusingUserValidator : IUserValidator<AppUser>
    {
        public Task<IdentityResult> ValidateAsync(UserManager<AppUser> manager, AppUser user) =>
            Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "TestRefused", Description = "Test reddi" }));
    }
}
