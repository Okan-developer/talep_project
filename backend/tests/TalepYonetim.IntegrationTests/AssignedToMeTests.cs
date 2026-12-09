using System.Net;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0011, AC-1 / AC-2 (R-1): "Bana Atanan İşler" — the requests assigned to the user now, and who gets none.</summary>
[Trait("Category", "Integration")]
public sealed class AssignedToMeTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheStaffMember_SeesTheirAssignedRequests_InEveryStatus_NewestFirst_AndNoOneElses()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        var first = await RequestApi.CreateAsync(client, scene.Requester.Token, "Birinci");
        var borasOwn = await RequestApi.CreateAsync(client, scene.Requester.Token, "Bora'nın");
        var unassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmamış");
        var completed = await RequestApi.CreateAsync(client, scene.Requester.Token, "Tamamlanan");
        foreach (var number in new[] { first, completed })
        {
            (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        }

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, borasOwn, scene.Bora.Id)).EnsureSuccessStatusCode();
        await RequestApi.SetStatusAsync(connectionString, completed, "Completed");

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);

        RequestApi.NumbersOf(page).ShouldBe([completed, first]);
        RequestApi.NumbersOf(page).ShouldNotContain(unassigned);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        page.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        page.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");
        var row = page.RootElement.GetProperty("items")[1];
        row.GetProperty("title").GetString().ShouldBe("Birinci");
        row.GetProperty("categoryName").GetString().ShouldBe("Hata Bildirimi");
        row.GetProperty("requesterName").GetString().ShouldBe(UnitScene.RequesterName);
        row.GetProperty("priority").GetString().ShouldBe("high");
        row.GetProperty("status").GetString().ShouldBe("assigned");
        row.TryGetProperty("createdAt", out _).ShouldBeTrue();
        row.TryGetProperty("assigneeName", out _).ShouldBeFalse();

        using var borasPage = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token);
        RequestApi.NumbersOf(borasPage).ShouldBe([borasOwn]);
    }

    [Fact]
    public async Task TwentyOneRequests_LeaveOneOnTheSecondPage()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var oldest = await RequestApi.CreateAsync(client, scene.Requester.Token, "En eski");
        await RequestApi.SetAssigneeAsync(connectionString, oldest, scene.Ayse.Id);
        await RequestApi.SetStatusAsync(connectionString, oldest, "Assigned");
        for (var i = 0; i < 20; i++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Talep {i}");
            await RequestApi.SetAssigneeAsync(connectionString, number, scene.Ayse.Id);
            await RequestApi.SetStatusAsync(connectionString, number, "Assigned");
        }

        using var second = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.AssignedPath}?page=2", scene.Ayse.Token);
        RequestApi.NumbersOf(second).ShouldBe([oldest]);
        second.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        second.RootElement.GetProperty("page").GetInt32().ShouldBe(2);

        using var invalid = await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.AssignedPath}?page=0");
        invalid.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AReassignedRequest_LeavesTheFormerAssigneesList_AndJoinsTheNewOnes()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();

        using var ayses = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);
        RequestApi.NumbersOf(ayses).ShouldBeEmpty();
        using var boras = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token);
        RequestApi.NumbersOf(boras).ShouldBe([number]);
    }

    [Fact]
    public async Task NoAssignedRequest_IsAnEmptyPage_ForStaff_AndForAManagerWithoutTheStaffRole()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await RequestApi.CreateAsync(client, scene.Requester.Token);

        foreach (var token in new[] { scene.Ayse.Token, scene.Manager.Token })
        {
            using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, token);
            RequestApi.NumbersOf(page).ShouldBeEmpty();
            page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);
        }
    }

    [Fact]
    public async Task RolesWithoutTheAssignmentsPermission_AreForbidden()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");

        foreach (var token in new[] { scene.Requester.Token, admin, departmentManager })
        {
            using var response = await RequestApi.GetAsync(client, token, RequestApi.AssignedPath);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var anonymous = await client.GetAsync(RequestApi.AssignedPath, TestContext.Current.CancellationToken);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AStaffMemberWhoLostTheStaffRole_NoLongerListsTheUnitsRequests()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");

        // the token still carries the permission (up to 15 minutes; plan 0010, Risk 3); the list does not show the request
        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);
        RequestApi.NumbersOf(page).ShouldBeEmpty();
    }
}
