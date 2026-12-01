using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TalepYonetim.Requests.Endpoints;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-9 and AC-10 (R-7, BR-17): only one's own requests, newest first, 20 a page.</summary>
[Trait("Category", "Integration")]
public sealed class MyRequestsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheList_ShowsOnlyTheUsersOwnRequests_NewestFirst_WithTheirColumns()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 11, 30, 9, 0, 0, TimeSpan.Zero));
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        using var client = host.CreateHttpsClient();
        var (_, mine) = await RequestApi.SignedInUserAsync(host, client, "ben@test.local");
        var (_, theirs) = await RequestApi.SignedInUserAsync(host, client, "o@test.local", "Admin");

        var first = await RequestApi.CreateAsync(client, mine, "Benim ilk talebim");
        time.Advance(TimeSpan.FromMinutes(1));
        await RequestApi.CreateAsync(client, theirs, "Başkasının talebi");
        time.Advance(TimeSpan.FromMinutes(1));
        var second = await RequestApi.CreateAsync(client, mine, "Benim ikinci talebim");

        using var page = await GetPageAsync(client, mine, "");
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var items = page.RootElement.GetProperty("items").EnumerateArray().ToArray();
        items.Select(i => i.GetProperty("number").GetString()).ShouldBe([second, first]);
        var row = items[0];
        row.GetProperty("title").GetString().ShouldBe("Benim ikinci talebim");
        row.GetProperty("itUnit").GetString().ShouldBe("software");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        row.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(new DateTimeOffset(2026, 11, 30, 9, 2, 0, TimeSpan.Zero));

        using var adminPage = await GetPageAsync(client, theirs, "");
        adminPage.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString())
            .ShouldBe(["Başkasının talebi"]); // an admin's list is their own too (AC-13)
    }

    [Fact]
    public async Task TwentyOneRequests_AreTwentyOnTheFirstPageAndOneOnTheSecond_AndThePageSizeIsFixed()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "cok@test.local");
        for (var i = 1; i <= 21; i++)
        {
            await RequestApi.CreateAsync(client, token, $"Talep {i}");
        }

        using var one = await GetPageAsync(client, token, "?page=1&pageSize=5");
        using var two = await GetPageAsync(client, token, "?page=2");
        using var beyond = await GetPageAsync(client, token, "?page=3");

        one.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        one.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        one.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        two.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("title").GetString()).ShouldBe(["Talep 1"]);
        beyond.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task ExactlyTwentyRequests_FitOnePage()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "yirmi@test.local");
        for (var i = 1; i <= 20; i++)
        {
            await RequestApi.CreateAsync(client, token, $"Talep {i}");
        }

        using var page = await GetPageAsync(client, token, "");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(20);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task APageBelowOne_IsATurkishValidationError(string pageNumber)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "sifir@test.local");

        using var response = await AuthClient.GetWithTokenAsync(client, $"{RequestApi.MinePath}?page={pageNumber}", token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("errors").GetProperty("page").EnumerateArray().Select(m => m.GetString())
            .ShouldBe([RequestEndpoints.InvalidPage]);
    }

    [Theory]
    [InlineData("107374184")] // (page - 1) * 20 no longer fits an int from here on
    [InlineData("2147483647")]
    public async Task AHugePageNumber_IsAnEmptyPage_NotAServerError(string pageNumber)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "buyuk@test.local");
        await RequestApi.CreateAsync(client, token, "Talep 1");

        using var page = await GetPageAsync(client, token, $"?page={pageNumber}");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        page.RootElement.GetProperty("page").GetInt32().ShouldBe(int.Parse(pageNumber, System.Globalization.CultureInfo.InvariantCulture));
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AUserWithoutRequests_GetsAnEmptyList()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "bos@test.local");

        using var page = await GetPageAsync(client, token, "");

        page.RootElement.GetProperty("items").GetArrayLength().ShouldBe(0);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AnAnonymousRequest_Gets401()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath, null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<JsonDocument> GetPageAsync(HttpClient client, string token, string query)
    {
        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath + query, token);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await RequestApi.JsonOf(response);
    }
}
