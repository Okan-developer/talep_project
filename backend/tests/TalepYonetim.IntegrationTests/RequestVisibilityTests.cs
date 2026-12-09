using System.Net;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0010, AC-7 (R-2, R-8; BR-17): who sees a request's detail once it can be assigned.</summary>
[Trait("Category", "Integration")]
public sealed class RequestVisibilityTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task OnlyTheCurrentAssignee_AmongTheStaff_SeesTheRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var path = $"{RequestApi.RequestsPath}/{number}";

        (await RequestApi.GetAsync(client, scene.Ayse.Token, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.GetAsync(client, scene.Ayse.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestApi.GetAsync(client, scene.Bora.Token, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();
        (await RequestApi.GetAsync(client, scene.Ayse.Token, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.GetAsync(client, scene.Bora.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AnAssigneeWhoLostTheStaffRole_NoLongerSeesTheRequest()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");

        (await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.RequestsPath}/{number}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        using var detail = await RequestApi.DetailAsync(client, scene.Manager.Token, number);
        detail.RootElement.GetProperty("assignee").GetProperty("id").GetGuid().ShouldBe(scene.Ayse.Id); // still assigned (R-5)
    }

    [Fact]
    public async Task TheOtherUnitsManager_AndTheAdmin_DoNotSeeTheRequest()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);

        foreach (var token in new[] { scene.SystemManager.Token, admin })
        {
            using var response = await RequestApi.GetAsync(client, token, $"{RequestApi.RequestsPath}/{number}");
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(response)).ShouldBe("request_not_found");
        }

        using var managed = await RequestApi.DetailAsync(client, scene.Manager.Token, number);
        managed.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    public async Task TheRequester_SeesTheAssigneeAndTheAssignmentHistory_ButCannotAssign()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number);

        detail.RootElement.GetProperty("assignee").GetProperty("name").GetString().ShouldBe(UnitScene.AyseName);
        detail.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeFalse();
        var history = detail.RootElement.GetProperty("history");
        history.GetArrayLength().ShouldBe(2);
        history[1].GetProperty("kind").GetString().ShouldBe("assigned");
        history[1].GetProperty("assigneeName").GetString().ShouldBe(UnitScene.AyseName);
    }
}
