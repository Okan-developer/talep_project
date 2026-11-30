using System.Net;
using System.Text.Json;
using Shouldly;
using TalepYonetim.Requests.Application;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0004, AC-3 and AC-6 (R-2, R-3, R-4): creating a request, and what the server refuses.</summary>
[Trait("Category", "Integration")]
public sealed class CreateRequestTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Theory]
    [InlineData("Requester")]
    [InlineData("DepartmentManager")]
    [InlineData("SoftwareStaff")]
    [InlineData("SystemStaff")]
    [InlineData("ItUnitManager")]
    [InlineData("Admin")]
    public async Task EveryRole_CreatesARequest_OwnedByThemInTheirDepartment_ForwardedToTheUnit(string role)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "olusturan@test.local", role);

        using var response = await RequestApi.PostAsync(client, token, RequestApi.ValidBody());

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        using var body = await RequestApi.JsonOf(response);
        var number = body.RootElement.GetProperty("number").GetString()!;
        response.Headers.Location!.ToString().ShouldBe($"/api/requests/{number}");
        body.RootElement.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        body.RootElement.GetProperty("itUnit").GetString().ShouldBe("software");
        body.RootElement.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        body.RootElement.GetProperty("priority").GetString().ShouldBe("high");

        (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT requester_id FROM requests.request WHERE number = '{number}'")).ShouldBe(userId);
        (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT requester_department_id FROM requests.request WHERE number = '{number}'"))
            .ShouldBe(AuthTestHost.SeedDepartmentId);
        (await RequestApi.ScalarAsync<string>(connectionString, $"SELECT status FROM requests.request WHERE number = '{number}'")).ShouldBe("ForwardedToUnit");
    }

    [Fact]
    public async Task ARequesterOrStatusInTheBody_IsIgnored()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "kendi@test.local");
        var someoneElse = await host.SeedUserAsync("baskasi@test.local", "Requester");

        using var response = await RequestApi.PostAsync(client, token, new
        {
            itUnit = "system",
            categoryId = RequestApi.Sunucu,
            priority = "low",
            title = "Sunucu yavaş",
            description = "Raporlama sunucusu çok yavaş açılıyor.",
            requesterId = someoneElse,
            status = "closed",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT requester_id FROM requests.request")).ShouldBe(userId);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT status FROM requests.request")).ShouldBe("ForwardedToUnit");
    }

    public static TheoryData<string, string, string> Refused() => new()
    {
        // field, value, expected message
        { "categoryId", RequestApi.Sunucu, CreateRequestHandler.CategoryNotInUnit }, // a BT Sistem category under BT Yazılım
        { "categoryId", "019ad000-0000-7000-8000-000000009999", ValidationMessages.InvalidChoice },
        { "categoryId", "not-an-id", ValidationMessages.InvalidChoice },
        { "itUnit", "network", ValidationMessages.InvalidChoice },
        { "priority", "urgent", ValidationMessages.InvalidChoice },
        { "title", "ab", ValidationMessages.TooShort(3) },
        { "title", new string('a', 201), ValidationMessages.TooLong(200) },
        { "title", "   ", ValidationMessages.RequiredField },
        { "description", "kısa", ValidationMessages.TooShort(10) },
        { "description", new string('a', 4001), ValidationMessages.TooLong(4000) },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task TheServer_RefusesAnInvalidField_WithATurkishFieldError_AndSavesNothing(string field, string value, string message)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "hatali@test.local");
        var body = JsonSerializer.SerializeToNode(RequestApi.ValidBody())!.AsObject();
        body[field] = value;

        using var response = await RequestApi.PostAsync(client, token, body);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var problem = await RequestApi.JsonOf(response);
        problem.RootElement.GetProperty("title").GetString().ShouldBe(ValidationMessages.Title);
        var errors = problem.RootElement.GetProperty("errors");
        errors.EnumerateObject().Select(e => e.Name).ShouldBe([field]);
        errors.GetProperty(field).EnumerateArray().Select(m => m.GetString()).ShouldBe([message]);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request")).ShouldBe(0);
    }

    [Fact]
    public async Task AnAnonymousRequest_Gets401()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var response = await RequestApi.PostAsync(client, null, RequestApi.ValidBody());

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
