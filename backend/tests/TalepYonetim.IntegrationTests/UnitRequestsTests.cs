using System.Net;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0010, AC-1 / AC-2 (R-1, R-3): "Birim Talepleri" — the managed unit's requests, and who gets none.</summary>
[Trait("Category", "Integration")]
public sealed class UnitRequestsTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AManager_SeesEveryRequestOfTheirUnit_InEveryStatus_NewestFirst_AndNothingOfTheOther()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        var first = await RequestApi.CreateAsync(client, scene.Requester.Token, "Birinci");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);
        var own = await RequestApi.CreateAsync(client, scene.Manager.Token, "Yöneticinin kendi talebi");
        var completed = await RequestApi.CreateAsync(client, scene.Requester.Token, "Tamamlanan");
        await RequestApi.SetStatusAsync(connectionString, completed, "Completed");

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token);
        RequestApi.NumbersOf(page).ShouldBe([completed, own, first]);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("software");
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(3);
        page.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);

        var row = page.RootElement.GetProperty("items")[2];
        row.GetProperty("title").GetString().ShouldBe("Birinci");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("requesterName").GetString().ShouldBe(UnitScene.RequesterName);
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        row.GetProperty("assigneeName").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
        row.TryGetProperty("createdAt", out _).ShouldBeTrue();
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");

        using var systemPage = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.SystemManager.Token);
        RequestApi.NumbersOf(systemPage).ShouldBe([system]);
        systemPage.RootElement.GetProperty("unit").GetString().ShouldBe("system");
    }

    [Fact]
    public async Task TwentyOneRequests_LeaveOneOnTheSecondPage()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oldest = await RequestApi.CreateAsync(client, scene.Requester.Token, "En eski");
        for (var i = 0; i < 20; i++)
        {
            await RequestApi.CreateAsync(client, scene.Requester.Token, $"Talep {i}");
        }

        using var second = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.UnitPath}?page=2", scene.Manager.Token);
        RequestApi.NumbersOf(second).ShouldBe([oldest]);
        second.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        second.RootElement.GetProperty("page").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task AManagerOutsideTheItDepartments_AndTheAdmin_ManageNoUnit_AndSeeNoRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);
        var (_, outside) = await RequestApi.SignedInNamedAsync(host, client, "Finans Yöneticisi", "finans@test.local", UserAdminApi.Finance, "ItUnitManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { outside, admin })
        {
            using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, token);
            page.RootElement.GetProperty("unit").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Null);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Fact]
    public async Task AManagerOfAnEmptyUnit_GetsTheUnitAndNoRequest()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token); // a BT Yazılım request: not BT Sistem's

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.SystemManager.Token);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }

    [Fact]
    public async Task RolesWithoutTheUnitPermission_AreForbidden()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        foreach (var token in new[] { scene.Requester.Token, scene.Ayse.Token })
        {
            using var response = await RequestApi.GetAsync(client, token, RequestApi.UnitPath);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var anonymous = await client.GetAsync(RequestApi.UnitPath, TestContext.Current.CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ADepartmentChange_AppliesFromTheNextRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);

        await host.MoveToDepartmentAsync(scene.Manager.Id, RequestApi.ItSystem);

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token);
        page.RootElement.GetProperty("unit").GetString().ShouldBe("system");
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }

    [Fact]
    public async Task APageBelowOne_IsRefused()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        using var response = await RequestApi.GetAsync(client, scene.Manager.Token, $"{RequestApi.UnitPath}?page=0");
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
