using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0005, AC-4 / AC-5 / AC-10 / AC-12 (R-4): editing a user over the API.</summary>
[Trait("Category", "Integration")]
public sealed class UserUpdateTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static readonly string[] ItUnitManagerAndRequester = ["ItUnitManager", "Requester"];
    private static readonly string[] RequesterOnly = ["Requester"];

    [Fact]
    public async Task ASavedEdit_ShowsInTheDetailAndTheList_AndAnEmailInTheBodyIsIgnored()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var version = await VersionOfAsync(client, token, id);

        using var saved = await UpdateAsync(client, token, id, new
        {
            fullName = "  Ayşe Demir  ",
            departmentId = Finance.ToString(),
            roles = ItUnitManagerAndRequester,
            email = "baska@test.local",
            version,
        });

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Demir");
        detail.RootElement.GetProperty("departmentName").GetString().ShouldBe("Finans");
        detail.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester", "ItUnitManager"]);
        detail.RootElement.GetProperty("email").GetString().ShouldBe("ayse@test.local");
        detail.RootElement.GetProperty("version").GetString().ShouldNotBe(version);
        using var list = await GetJsonAsync(client, $"{UsersPath}?search=ayşe", token);
        var row = list.RootElement.GetProperty("items").EnumerateArray().Single();
        row.GetProperty("fullName").GetString().ShouldBe("Ayşe Demir");
        row.GetProperty("departmentName").GetString().ShouldBe("Finans");
        (await AuthClient.LoginAsync(client, "ayse@test.local", AuthTestHost.Password)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    public static TheoryData<string, string?, string[], string> Invalid => new()
    {
        { "fullName", "", ["Requester"], "Bu alan zorunludur." },
        { "fullName", "   ", ["Requester"], "Bu alan zorunludur." },
        { "fullName", "A", ["Requester"], "En az 2 karakter olmalıdır." },
        { "fullName", new string('a', 101), ["Requester"], "En fazla 100 karakter olabilir." },
        { "roles", "Ayşe Yılmaz", [], "En az bir rol seçin." },
        { "roles", "Ayşe Yılmaz", ["Owner"], "Geçerli bir seçim yapın." },
    };

    [Theory]
    [MemberData(nameof(Invalid))]
    public async Task TheServer_RefusesAnInvalidField_WithATurkishFieldError_AndChangesNothing(
        string field, string? fullName, string[] roles, string message)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var version = await VersionOfAsync(client, token, id);

        using var refused = await UpdateAsync(client, token, id, new { fullName, departmentId = Finance.ToString(), roles, version });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsOf(refused))[field].ShouldBe([message]);
        await AssertUnchangedAsync(client, token, id, version, connectionString);
    }

    [Theory]
    [InlineData("019aa000-0000-7000-8000-000000000099")]
    [InlineData("muhasebe")]
    public async Task AnUnknownDepartment_IsAFieldError_AndChangesNothing(string department)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var version = await VersionOfAsync(client, token, id);

        using var refused = await UpdateAsync(
            client, token, id, new { fullName = "Ayşe Demir", departmentId = department, roles = RequesterOnly, version });

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorsOf(refused))["departmentId"].ShouldBe(["Geçerli bir seçim yapın."]);
        await AssertUnchangedAsync(client, token, id, version, connectionString);
    }

    [Fact]
    public async Task AnUnknownOrMalformedUser_IsNotFound()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var body = EditBody("Ayşe Demir", Finance, ["Requester"], "x");

        using var unknown = await UpdateAsync(client, token, Guid.CreateVersion7(), body);
        using var malformed = await SendAsync(client, HttpMethod.Put, $"{UsersPath}/abc", token, body);
        using var deactivate = await SendAsync(client, HttpMethod.Post, $"{UsersPath}/{Guid.CreateVersion7()}/deactivate", token, new { version = "x" });

        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await DetailOf(unknown)).ShouldBe("Kullanıcı bulunamadı.");
        malformed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        deactivate.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SavingWithoutAChange_Succeeds_AndKeepsTheVersion()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var version = await VersionOfAsync(client, token, id);

        using var saved = await UpdateAsync(client, token, id, EditBody(" Ayşe Yılmaz ", Accounting, ["Requester"], version));

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await VersionOfAsync(client, token, id)).ShouldBe(version);
    }

    [Fact]
    public async Task StaleVersion_AfterAnotherAdminsEdit_IsRefused_AndTheFirstEditStays()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (first, token) = await SignedInAdminAsync(host, client);
        var (_, secondToken) = await SignedInAdminAsync(host, client, "ikinci@test.local");
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var opened = await VersionOfAsync(client, token, id);
        var openedBySecond = await VersionOfAsync(client, secondToken, id);

        using var firstSave = await UpdateAsync(client, token, id, EditBody("Ayşe Demir", Finance, ["Requester"], opened));
        using var secondSave = await UpdateAsync(client, secondToken, id, EditBody("Ayşe Kaya", HumanResources, ["Admin"], openedBySecond));

        firstSave.StatusCode.ShouldBe(HttpStatusCode.OK);
        secondSave.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DetailOf(secondSave)).ShouldBe("Bu kullanıcı siz düzenlerken değiştirildi. Sayfayı yenileyip tekrar deneyin.");
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Demir");
        detail.RootElement.GetProperty("departmentId").GetGuid().ShouldBe(Finance);
        (await AuditOfAsync(connectionString, id)).ShouldHaveSingleItem().Actor.ShouldBe(first);
    }

    [Fact]
    public async Task TheUsersOwnFailedLogin_DoesNotRefuseTheAdministratorsSave_OrDeactivation()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var opened = await VersionOfAsync(client, token, id);

        // review 0005 round 1, M-2: a failed login renews Identity's ConcurrencyStamp, not the administration version
        (await AuthClient.LoginAsync(client, "ayse@test.local", "Yanlis.Parola1!")).Dispose();
        using var saved = await UpdateAsync(client, token, id, EditBody("Ayşe Demir", Accounting, ["Requester"], opened));
        var afterSave = await VersionOfAsync(client, token, id);
        (await AuthClient.LoginAsync(client, "ayse@test.local", "Yanlis.Parola1!")).Dispose();
        using var deactivated = await SetActiveAsync(client, token, id, activate: false, afterSave);

        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        deactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FailedLoginsAtTheSameTime_NeverTurnASaveIntoAServerError()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");

        // review 0005 round 1, L-1: a login that commits between the handler's read and its save
        for (var round = 0; round < 15; round++)
        {
            var version = await VersionOfAsync(client, token, id);
            var save = UpdateAsync(client, token, id, EditBody($"Ayşe Deneme {round:D2}", Accounting, ["Requester"], version));
            // what a failed login writes (AccessFailedAsync), without the login rate limit in the way
            var failures = Enumerable.Range(0, 3).Select(_ => FailedLoginAsync(host, id)).ToArray();
            using var saved = await save;
            await Task.WhenAll(failures);

            saved.StatusCode.ShouldBe(HttpStatusCode.OK, $"round {round}");
        }
    }

    [Fact]
    public async Task StaleVersion_AfterADeactivation_IsRefused()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, token) = await SignedInAdminAsync(host, client);
        var (_, secondToken) = await SignedInAdminAsync(host, client, "ikinci@test.local");
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        var openedBySecond = await VersionOfAsync(client, secondToken, id);

        using var deactivated = await SetActiveFreshAsync(client, token, id, activate: false);
        using var secondSave = await UpdateAsync(client, secondToken, id, EditBody("Ayşe Kaya", Accounting, ["Requester"], openedBySecond));
        using var secondReactivate = await SetActiveAsync(client, secondToken, id, activate: true, openedBySecond);

        deactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
        secondSave.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        secondReactivate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Yılmaz");
        detail.RootElement.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        (await AuditOfAsync(connectionString, id)).Count.ShouldBe(1);
    }

    private static async Task FailedLoginAsync(AuthTestHost host, Guid id)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByIdAsync(id.ToString());
        await users.AccessFailedAsync(user!); // may lose to the save: then it reports a concurrency failure, as a login would
    }

    private static async Task<Dictionary<string, string[]>> ErrorsOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").EnumerateObject()
            .ToDictionary(p => p.Name, p => p.Value.EnumerateArray().Select(v => v.GetString()!).ToArray());
    }

    private static async Task AssertUnchangedAsync(HttpClient client, string token, Guid id, string version, string connectionString)
    {
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe("Ayşe Yılmaz");
        detail.RootElement.GetProperty("departmentId").GetGuid().ShouldBe(Accounting);
        detail.RootElement.GetProperty("version").GetString().ShouldBe(version);
        (await AuditOfAsync(connectionString, id)).ShouldBeEmpty();
    }
}
