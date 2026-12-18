using System.Net;
using System.Text.Json;
using Shouldly;
using TalepYonetim.Requests.Endpoints;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-12 and AC-13 (R-8, BR-17): the owner's detail; for everyone else, "not found".</summary>
[Trait("Category", "Integration")]
public sealed class RequestDetailTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheOwner_SeesTheFieldsAndTheCreatedHistoryLine()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "sahip@test.local");
        var number = await RequestApi.CreateAsync(client, token);

        using var response = await AuthClient.GetWithTokenAsync(client, $"{RequestApi.RequestsPath}/{number}", token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        var detail = body.RootElement;
        detail.GetProperty("number").GetString().ShouldBe(number);
        detail.GetProperty("title").GetString().ShouldBe("Yazıcı çalışmıyor");
        detail.GetProperty("description").GetString().ShouldBe("Üçüncü kattaki yazıcı kağıt sıkıştırıyor.");
        detail.GetProperty("itUnit").GetString().ShouldBe("software");
        detail.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        detail.GetProperty("priority").GetString().ShouldBe("high");
        detail.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        var line = detail.GetProperty("history").EnumerateArray().ShouldHaveSingleItem();
        line.GetProperty("kind").GetString().ShouldBe("created");
        line.GetProperty("actorName").GetString().ShouldBe("Test sahip@test.local");
        line.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
    }

    [Theory]
    [InlineData("Requester")]
    [InlineData("DepartmentManager")]
    [InlineData("SoftwareStaff")]
    [InlineData("SystemStaff")]
    [InlineData("ItUnitManager")]
    [InlineData("Admin")]
    public async Task SomeoneElsesRequest_AnswersExactlyLikeAMissingOrMalformedNumber(string role)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, owner) = await RequestApi.SignedInUserAsync(host, client, "sahibi@test.local");
        var (_, other) = await RequestApi.SignedInUserAsync(host, client, "diger@test.local", role);
        // BT Yazılım's staff see its forwarded, unassigned requests (spec 0018, R-1): theirs is the other unit's
        var number = role == "SoftwareStaff" ? await RequestApi.CreateSystemAsync(client, owner) : await RequestApi.CreateAsync(client, owner);

        var someoneElses = await NotFoundBodyAsync(client, other, number);
        var missing = await NotFoundBodyAsync(client, other, "TLP-2026-999999");
        var malformed = await NotFoundBodyAsync(client, other, "bozuk-numara");

        someoneElses.ShouldBe(missing);
        malformed.ShouldBe(missing);
        missing.ShouldBe($"404|{RequestEndpoints.NotFoundTitle}|{RequestEndpoints.NotFoundDetail}|{RequestEndpoints.NotFoundCode}");
    }

    [Fact]
    public async Task AnAnonymousRequest_Gets401()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await AuthClient.GetWithTokenAsync(client, $"{RequestApi.RequestsPath}/TLP-2026-000001", null);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    /// <summary>The 404 body without its per-request traceId, which is the only part allowed to differ.</summary>
    private static async Task<string> NotFoundBodyAsync(HttpClient client, string token, string number)
    {
        using var response = await AuthClient.GetWithTokenAsync(client, $"{RequestApi.RequestsPath}/{number}", token);
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var body = await RequestApi.JsonOf(response);
        var names = body.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
        names.ShouldBe(["code", "detail", "status", "title", "traceId", "type"]);
        string Text(string name) => body.RootElement.GetProperty(name).ValueKind == JsonValueKind.Number
            ? body.RootElement.GetProperty(name).GetInt32().ToString(System.Globalization.CultureInfo.InvariantCulture)
            : body.RootElement.GetProperty(name).GetString()!;
        return $"{Text("status")}|{Text("title")}|{Text("detail")}|{Text("code")}";
    }
}
