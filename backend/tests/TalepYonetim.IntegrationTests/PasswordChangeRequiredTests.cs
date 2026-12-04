using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0006, AC-6 / AC-7 / AC-12 (R-6): a created user must change the initial password before anything else.</summary>
[Trait("Category", "Integration")]
public sealed partial class PasswordChangeRequiredTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "yeni.kisi@test.local";
    private const string NewPassword = "kendi-yeni-parolam";
    private const string GateMessage = "Devam etmek için parolanızı değiştirmeniz gerekiyor.";
    private static readonly string[] AllRoles = ["Requester", "DepartmentManager", "SoftwareStaff", "SystemStaff", "ItUnitManager", "Admin"];

    [Fact]
    public async Task EveryOtherRequest_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        // every role: authorization lets each endpoint through, so only the gate can refuse
        var (_, initial) = await CreateUserApi.CreateUserAsync(client, adminToken, Email, AllRoles);
        var other = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var otherVersion = await VersionOfAsync(client, adminToken, other);

        using var login = await AuthClient.LoginAsync(client, Email, initial);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MustChangePasswordOf(login)).ShouldBeTrue();
        var token = await AuthClient.AccessTokenOf(login);
        var refresh = AuthClient.RefreshCookieOf(login)!;
        var usersBefore = await CountAsync(connectionString, "identity.\"user\"");

        var guarded = ProductEndpoints(host)
            .Where(e => e.Endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null && e.Key != "POST /api/auth/password")
            .ToList();
        guarded.Select(e => e.Key).ShouldContain("GET /api/requests/mine");
        guarded.Select(e => e.Key).ShouldContain("POST /api/requests/");
        guarded.Select(e => e.Key).ShouldContain("GET /api/auth/profile");
        guarded.Select(e => e.Key).ShouldContain("POST /api/admin/users");
        foreach (var (key, method, path, _) in guarded)
        {
            var body = key switch
            {
                "POST /api/requests/" => RequestApi.ValidBody(),
                "POST /api/admin/users" => CreateUserApi.Body(email: "baska@test.local"),
                "PUT /api/admin/users/{id}" => EditBody("Ayşe Demir", Finance, ["Admin"], otherVersion),
                _ when method == "POST" => new { version = otherVersion },
                _ => null,
            };
            using var response = await SendAsync(client, new HttpMethod(method), path.Replace(Placeholder, other.ToString(), StringComparison.Ordinal), token, body);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, key);
            (await CodeOf(response)).ShouldBe("password_change_required", key);
            (await DetailOf(response)).ShouldBe(GateMessage, key);
        }

        (await CountAsync(connectionString, "requests.request")).ShouldBe(0);
        (await CountAsync(connectionString, "identity.\"user\"")).ShouldBe(usersBefore);
        (await VersionOfAsync(client, adminToken, other)).ShouldBe(otherVersion);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log")).ShouldBe(1); // the create only

        // Refresh and logout still work; the refreshed session is still gated; a new sign-in is gated again.
        using var refreshed = await AuthClient.PostWithCookieAsync(client, RefreshPath, refresh);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MustChangePasswordOf(refreshed)).ShouldBeTrue();
        using var stillGated = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath, await AuthClient.AccessTokenOf(refreshed));
        stillGated.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var logout = await AuthClient.PostWithCookieAsync(client, "/api/auth/logout", AuthClient.RefreshCookieOf(refreshed));
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var again = await AuthClient.LoginAsync(client, Email, initial);
        (await MustChangePasswordOf(again)).ShouldBeTrue();
        (await IsGatedAsync(client, await AuthClient.AccessTokenOf(again))).ShouldBeTrue();
    }

    [Fact]
    public async Task AChange_LiftsTheGate_AndTheInitialPasswordStops()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (_, initial) = await CreateUserApi.CreateUserAsync(client, adminToken, "Yeni.Kisi@Test.Local", "Requester");
        var (token, refresh) = await AuthClient.SignInAsync(client, "yeni.kisi@test.local", initial); // S-5: any letter case

        using var changed = await PasswordApi.ChangeAsync(client, token, refresh, initial, NewPassword);

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        // The frontend refreshes the session: the new access token has no gate.
        using var refreshed = await AuthClient.PostWithCookieAsync(client, RefreshPath, refresh);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MustChangePasswordOf(refreshed)).ShouldBeFalse();
        var fresh = await AuthClient.AccessTokenOf(refreshed);
        (await IsGatedAsync(client, fresh)).ShouldBeFalse();
        using var me = await AuthClient.GetWithTokenAsync(client, "/api/auth/me", fresh);
        using (var meBody = JsonDocument.Parse(await me.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)))
        {
            meBody.RootElement.GetProperty("mustChangePassword").GetBoolean().ShouldBeFalse();
            meBody.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester"]);
        }

        (await RequestApi.PostAsync(client, fresh, RequestApi.ValidBody())).StatusCode.ShouldBe(HttpStatusCode.Created);

        using var withInitial = await AuthClient.LoginAsync(client, "yeni.kisi@test.local", initial);
        withInitial.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var withNew = await AuthClient.LoginAsync(client, "YENI.KISI@TEST.LOCAL", NewPassword);
        withNew.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MustChangePasswordOf(withNew)).ShouldBeFalse(); // the next sign-in has no screen
        (await IsGatedAsync(client, await AuthClient.AccessTokenOf(withNew))).ShouldBeFalse();
    }

    [Fact]
    public async Task Rules_AndLockout_OfSpec0007_Apply()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (id, initial) = await CreateUserApi.CreateUserAsync(client, adminToken, Email, "Requester");
        var (token, refresh) = await AuthClient.SignInAsync(client, Email, initial);

        using var same = await PasswordApi.ChangeAsync(client, token, refresh, initial, initial);
        using var tooShort = await PasswordApi.ChangeAsync(client, token, refresh, initial, "123456789");
        using var mismatch = await PasswordApi.ChangeAsync(client, token, refresh, initial, NewPassword, NewPassword + "x");
        using var wrong = await PasswordApi.ChangeAsync(client, token, refresh, "yanlis-ilk-parola", NewPassword);

        (await CreateUserApi.ErrorsOf(same))["newPassword"].ShouldBe(["Yeni parola mevcut paroladan farklı olmalıdır."]);
        (await CreateUserApi.ErrorsOf(tooShort))["newPassword"].ShouldBe(["En az 10 karakter olmalıdır."]);
        (await CreateUserApi.ErrorsOf(mismatch))["newPasswordConfirmation"].ShouldBe(["Yeni parola ile tekrarı aynı değil."]);
        (await CreateUserApi.ErrorsOf(wrong))["currentPassword"].ShouldBe(["Mevcut parola hatalı."]);
        (await RequestApi.ScalarAsync<int>(connectionString, $"SELECT access_failed_count FROM identity.\"user\" WHERE id = '{id}'")).ShouldBe(1);
        (await IsGatedAsync(client, token)).ShouldBeTrue(); // nothing was changed

        for (var i = 0; i < 4; i++)
        {
            (await PasswordApi.ChangeAsync(client, token, refresh, "yanlis-ilk-parola", NewPassword)).Dispose();
        }

        using var locked = await PasswordApi.ChangeAsync(client, token, refresh, initial, NewPassword);
        (await CreateUserApi.ErrorsOf(locked))["currentPassword"].Single().ShouldStartWith("Hesap geçici olarak kilitlendi.");
        (await AuthClient.LoginAsync(client, Email, initial)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await RequestApi.ScalarAsync<bool>(connectionString, $"SELECT must_change_password FROM identity.\"user\" WHERE id = '{id}'")).ShouldBeTrue();
    }

    [Fact]
    public async Task ADeactivatedPendingUser_GetsAccountDisabled_AndTheGateReturns()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (id, initial) = await CreateUserApi.CreateUserAsync(client, adminToken, Email, "Requester");

        (await SetActiveFreshAsync(client, adminToken, id, activate: false)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var disabled = await AuthClient.LoginAsync(client, Email, initial);

        disabled.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await DetailOf(disabled)).ShouldBe("Hesabınız kullanıma kapalı. Sistem Yöneticinize başvurun.");

        (await SetActiveFreshAsync(client, adminToken, id, activate: true)).StatusCode.ShouldBe(HttpStatusCode.OK);
        using var back = await AuthClient.LoginAsync(client, Email, initial);
        back.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await MustChangePasswordOf(back)).ShouldBeTrue();
        (await IsGatedAsync(client, await AuthClient.AccessTokenOf(back))).ShouldBeTrue();
    }

    [Fact]
    public async Task APendingAdmin_CannotAdministerUsers()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (_, initial) = await CreateUserApi.CreateUserAsync(client, adminToken, "yeni.yonetici@test.local", "Admin");
        var other = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var version = await VersionOfAsync(client, adminToken, other);
        var (token, _) = await AuthClient.SignInAsync(client, "yeni.yonetici@test.local", initial);
        var usersBefore = await CountAsync(connectionString, "identity.\"user\"");

        using var list = await SendAsync(client, HttpMethod.Get, UsersPath, token);
        using var create = await CreateUserApi.CreateAsync(client, token, CreateUserApi.Body(email: "baska@test.local", roles: ["Admin"]));
        using var edit = await UpdateAsync(client, token, other, EditBody("Ayşe Demir", Finance, ["Admin"], version));
        using var deactivate = await SetActiveAsync(client, token, other, activate: false, version);

        foreach (var response in new[] { list, create, edit, deactivate })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await DetailOf(response)).ShouldBe(GateMessage);
        }

        (await CountAsync(connectionString, "identity.\"user\"")).ShouldBe(usersBefore);
        (await VersionOfAsync(client, adminToken, other)).ShouldBe(version);
    }

    private const string Placeholder = "00000000-0000-0000-0000-000000000000";

    private static async Task<bool> MustChangePasswordOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("user").GetProperty("mustChangePassword").GetBoolean();
    }

    private static async Task<bool> IsGatedAsync(HttpClient client, string token)
    {
        using var response = await AuthClient.GetWithTokenAsync(client, RequestApi.MinePath, token);
        if (response.StatusCode == HttpStatusCode.OK)
        {
            return false;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await CodeOf(response)).ShouldBe("password_change_required");
        return true;
    }

    private static Task<long> CountAsync(string connectionString, string table) =>
        RequestApi.ScalarAsync<long>(connectionString, $"SELECT count(*) FROM {table}");

    private static IEnumerable<(string Key, string Method, string Path, RouteEndpoint Endpoint)> ProductEndpoints(AuthTestHost host) =>
        host.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText is { } raw && !raw.StartsWith("/test/", StringComparison.Ordinal))
            .SelectMany(e => (e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? ["GET"])
                .Select(method => ($"{method} {e.RoutePattern.RawText}", method, RouteParameter().Replace(e.RoutePattern.RawText!, Placeholder), e)))
            .DistinctBy(e => e.Item1);

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParameter();
}
