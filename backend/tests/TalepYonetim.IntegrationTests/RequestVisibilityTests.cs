using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0010, AC-7 (R-2, R-8; BR-17): who sees a request's detail once it can be assigned. Spec 0018, AC-4…AC-7 (R-1,
/// R-5, R-6): the unit's staff see its forwarded, unassigned requests too.
/// </summary>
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

        // forwarded and unassigned, every staff member of the unit sees it (spec 0018, R-1; it was 404 before 0018)
        (await RequestApi.GetAsync(client, scene.Ayse.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestApi.GetAsync(client, scene.Bora.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);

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

    [Fact]
    public async Task Staff_SeeForwardedDetail_WithoutAssignmentOrWorkActions()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        foreach (var token in new[] { scene.Ayse.Token, scene.Bora.Token })
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            detail.RootElement.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
            detail.RootElement.GetProperty("history").GetArrayLength().ShouldBe(1);
            detail.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeTrue();
        }

        // the other unit's staff do not: 404 like a missing request (R-6)
        using var other = await RequestApi.GetAsync(client, systemStaff, $"{RequestApi.RequestsPath}/{number}");
        other.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UserAdminApi.CodeOf(other)).ShouldBe("request_not_found");
    }

    [Fact]
    public async Task Staff_LoseForwarded_OnceAssignedToOther()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.RequestsPath}/{number}")).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using (var detail = await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.RequestsPath}/{number}"))
        {
            detail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        foreach (var isInternal in new[] { false, true })
        {
            using var comment = await RequestApi.CommentAsync(client, scene.Ayse.Token, number, "Yorum", isInternal);
            comment.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(comment)).ShouldBe("request_not_found");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task Staff_KeepIt_WhenAssignedToThem()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        using var forwarded = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Ayse.Token);
        RequestApi.NumbersOf(forwarded).ShouldBe([number]);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using var detail = await RequestApi.DetailAsync(client, scene.Ayse.Token, number);
        detail.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeTrue();
        using var mine = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token);
        RequestApi.NumbersOf(mine).ShouldBe([number]);
        using var unitList = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Ayse.Token);
        RequestApi.NumbersOf(unitList).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Assigned")]
    [InlineData("InProgress")]
    [InlineData("Completed")]
    [InlineData("PendingApproval")]
    [InlineData("Cancelled")]
    public async Task Staff_OutOfScope_DetailAndComments404(string status)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");

        // the unit's unassigned request in another status (test data), and the other unit's forwarded request
        var notForwarded = await RequestApi.CreateAsync(client, scene.Requester.Token, "Başka durumda");
        await RequestApi.SetStatusAsync(connectionString, notForwarded, status);
        var otherUnits = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        foreach (var (token, number) in new[] { (scene.Ayse.Token, notForwarded), (scene.Ayse.Token, otherUnits), (systemStaff, notForwarded) })
        {
            var before = await RequestApi.FootprintAsync(connectionString, number);
            using (var detail = await RequestApi.GetAsync(client, token, $"{RequestApi.RequestsPath}/{number}"))
            {
                detail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
                (await UserAdminApi.CodeOf(detail)).ShouldBe("request_not_found");
            }

            using (var comment = await RequestApi.CommentAsync(client, token, number, "Yorum"))
            {
                comment.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            }

            (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        }
    }

    [Fact]
    public async Task Staff_Deactivated_Or_RoleRemoved_SeeNothing()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var path = $"{RequestApi.RequestsPath}/{number}";
        (await RequestApi.GetAsync(client, scene.Ayse.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await RequestApi.GetAsync(client, scene.Bora.Token, path)).StatusCode.ShouldBe(HttpStatusCode.OK);

        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");
        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Bora.Id, isActive: false);

        // their still valid sessions: the detail is not found (G6); the list: UnitRequestsTests
        foreach (var token in new[] { scene.Ayse.Token, scene.Bora.Token })
        {
            (await RequestApi.GetAsync(client, token, path)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }
    }

    [Fact]
    public async Task Staff_RoleGranted_SeesAfterNewSession()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var (deniz, before) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Yeni", "deniz@test.local", RequestApi.ItSoftware, "Requester");
        (await RequestApi.GetAsync(client, before, $"{RequestApi.RequestsPath}/{number}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = await users.FindByIdAsync(deniz.ToString());
            user.ShouldNotBeNull();
            (await users.AddToRoleAsync(user, "SoftwareStaff")).Succeeded.ShouldBeTrue();
        }

        var (after, _) = await AuthClient.SignInAsync(client, "deniz@test.local");
        (await RequestApi.GetAsync(client, after, $"{RequestApi.RequestsPath}/{number}")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
