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

    private static async Task<string?> DetailOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("detail").GetString();
    }
}
