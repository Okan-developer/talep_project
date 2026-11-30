using System.Net;
using Npgsql;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-1 (R-1): seven categories in their units, each on a workflow without steps.</summary>
[Trait("Category", "Integration")]
public sealed class CategorySeedTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly (string Unit, string Name)[] Expected =
    [
        ("Software", "Hata Bildirimi"),
        ("Software", "Yeni Geliştirme"),
        ("Software", "Değişiklik Talebi"),
        ("System", "Donanım"),
        ("System", "Yetki/Erişim"),
        ("System", "Sunucu"),
        ("System", "Ağ"),
    ];

    [Fact]
    public async Task Startup_SeedsTheSevenCategoriesWithoutApprovalSteps_AndASecondStartupDoesNotDuplicate()
    {
        var connectionString = await postgres.CreateDatabaseAsync();

        await StartApiAsync(connectionString);
        (await ReadCategoriesAsync(connectionString)).ShouldBe(Expected);

        await StartApiAsync(connectionString);
        (await ReadCategoriesAsync(connectionString)).ShouldBe(Expected);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM catalog.approval_step")).ShouldBe(0);
    }

    [Fact]
    public async Task TheCategoryList_GivesEverySignedInUserTheCategoriesByUnitInOrder()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.CategoriesPath, host.CreateAccessToken("Requester"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.EnumerateArray()
            .Select(c => (c.GetProperty("itUnit").GetString(), c.GetProperty("name").GetString()))
            .ShouldBe(Expected.Select(e => ((string?)(e.Unit == "Software" ? "software" : "system"), (string?)e.Name)));
    }

    [Fact]
    public async Task TheCategoryList_NeedsASignedInUser()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.CategoriesPath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task StartApiAsync(string connectionString)
    {
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient(); // host start applies pending migrations and seeds
        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.CategoriesPath, host.CreateAccessToken("Requester"));
        response.EnsureSuccessStatusCode();
    }

    private static async Task<List<(string Unit, string Name)>> ReadCategoriesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            """
            SELECT c.it_unit, c.name, (SELECT count(*) FROM catalog.approval_step s WHERE s.workflow_id = c.workflow_id)
            FROM catalog.request_category c
            ORDER BY c.it_unit, c.sort_order
            """,
            connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var rows = new List<(string, string)>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            reader.GetInt64(2).ShouldBe(0, "every seeded category goes straight to its unit");
            rows.Add((reader.GetString(0), reader.GetString(1)));
        }

        return rows;
    }
}
