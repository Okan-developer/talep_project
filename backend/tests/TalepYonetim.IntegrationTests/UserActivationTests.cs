using System.Net;
using System.Text.Json;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0005, AC-6 / AC-7 (R-5, R-6): a deactivated user's login and sessions, and the effect of a change on open sessions.</summary>
[Trait("Category", "Integration")]
public sealed class UserActivationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Disabled = "Hesabınız kullanıma kapalı. Sistem Yöneticinize başvurun.";
    private const string WrongCredentials = "E-posta ya da parola hatalı.";

    [Fact]
    public async Task ADeactivatedUser_WithTheRightPassword_IsToldTheAccountIsClosed()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var id = await host.SeedUserAsync("pasif@test.local", "Requester");
        await UserAdminApi.SetActiveDirectlyAsync(host, id, false);

        using var response = await AuthClient.LoginAsync(client, "pasif@test.local", AuthTestHost.Password);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DetailOf(response)).ShouldBe(Disabled);
        AuthClient.RefreshCookieOf(response).ShouldBeNull();
    }

    [Fact]
    public async Task ADeactivatedUser_WithAWrongPassword_GetsTheSameAnswerAsAnActiveOne()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var id = await host.SeedUserAsync("pasif2@test.local", "Requester");
        await host.SeedUserAsync("aktif2@test.local", "Requester");
        await UserAdminApi.SetActiveDirectlyAsync(host, id, false);

        using var deactivated = await AuthClient.LoginAsync(client, "pasif2@test.local", "Yanlis.Parola1!");
        using var active = await AuthClient.LoginAsync(client, "aktif2@test.local", "Yanlis.Parola1!");

        deactivated.StatusCode.ShouldBe(active.StatusCode);
        (await DetailOf(deactivated)).ShouldBe(WrongCredentials);
        (await DetailOf(active)).ShouldBe(WrongCredentials);
    }

    [Fact]
    public async Task ADeactivatedUsersOpenSession_CannotBeRefreshed_AndReactivationLetsThemIn()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var id = await host.SeedUserAsync("oturum.pasif@test.local", "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "oturum.pasif@test.local");

        await UserAdminApi.SetActiveDirectlyAsync(host, id, false);
        using var refused = await AuthClient.PostWithCookieAsync(client, UserAdminApi.RefreshPath, refresh);
        await UserAdminApi.SetActiveDirectlyAsync(host, id, true);
        using var again = await AuthClient.LoginAsync(client, "oturum.pasif@test.local", AuthTestHost.Password);

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RoleChange_EndsTheOpenSession_AndTheNextLoginHasTheNewMenu()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var id = await UserAdminApi.SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", UserAdminApi.Accounting, "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");

        (await UserAdminApi.UpdateFreshAsync(client, admin, id, "Ayşe Yılmaz", UserAdminApi.Accounting, "Requester", "ItUnitManager"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        using var refused = await AuthClient.PostWithCookieAsync(client, UserAdminApi.RefreshPath, refresh);
        var (granted, _) = await AuthClient.SignInAsync(client, "ayse@test.local");
        (await UserAdminApi.UpdateFreshAsync(client, admin, id, "Ayşe Yılmaz", UserAdminApi.Accounting, "Requester"))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var (revoked, _) = await AuthClient.SignInAsync(client, "ayse@test.local");

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await PermissionsOf(client, granted)).ShouldContain("requests.view_all");
        (await PermissionsOf(client, revoked)).ShouldNotContain("requests.view_all");
    }

    [Fact]
    public async Task DepartmentChange_EndsTheOpenSession()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var id = await UserAdminApi.SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", UserAdminApi.Accounting, "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");

        (await UserAdminApi.UpdateFreshAsync(client, admin, id, "Ayşe Yılmaz", UserAdminApi.Finance, "Requester")).Dispose();
        using var refused = await AuthClient.PostWithCookieAsync(client, UserAdminApi.RefreshPath, refresh);

        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task NameChangeOnly_KeepsTheSession_AndTheRefreshShowsTheNewName()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var id = await UserAdminApi.SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", UserAdminApi.Accounting, "Requester");
        var (_, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");

        (await UserAdminApi.UpdateFreshAsync(client, admin, id, "Ayşe Demir", UserAdminApi.Accounting, "Requester")).Dispose();
        using var refreshed = await AuthClient.PostWithCookieAsync(client, UserAdminApi.RefreshPath, refresh);

        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await refreshed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("user").GetProperty("fullName").GetString().ShouldBe("Ayşe Demir");
    }

    [Fact]
    public async Task Deactivation_ShowsPassive_EndsTheSession_KeepsTheRequests_AndReactivationLetsThemIn()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var id = await UserAdminApi.SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", UserAdminApi.Accounting, "Requester");
        var (access, refresh) = await AuthClient.SignInAsync(client, "ayse@test.local");
        var number = await RequestApi.CreateAsync(client, access);

        (await UserAdminApi.SetActiveFreshAsync(client, admin, id, activate: false)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var list = await UserAdminApi.GetJsonAsync(client, $"{UserAdminApi.UsersPath}?search=ayşe", admin);
        using var refused = await AuthClient.PostWithCookieAsync(client, UserAdminApi.RefreshPath, refresh);
        using var login = await AuthClient.LoginAsync(client, "ayse@test.local", AuthTestHost.Password);

        list.RootElement.GetProperty("items")[0].GetProperty("isActive").GetBoolean().ShouldBeFalse();
        refused.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DetailOf(login)).ShouldBe(Disabled);
        (await RequestApi.ScalarAsync<long>(connectionString, $"SELECT count(*) FROM requests.request WHERE number = '{number}'")).ShouldBe(1);

        (await UserAdminApi.SetActiveFreshAsync(client, admin, id, activate: true)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var again = await AuthClient.LoginAsync(client, "ayse@test.local", AuthTestHost.Password);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static async Task<string[]> PermissionsOf(HttpClient client, string accessToken)
    {
        using var me = await AuthClient.GetWithTokenAsync(client, "/api/auth/me", accessToken);
        using var body = JsonDocument.Parse(await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray();
    }

    private static async Task<string?> DetailOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("detail").GetString();
    }
}
