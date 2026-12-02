using System.Net;
using Shouldly;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0005, AC-8 (R-7): no administrator locks themselves or the system out, even concurrently.</summary>
[Trait("Category", "Integration")]
public sealed class AdminGuardTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AnAdmin_CannotDeactivateThemselves()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (me, token) = await SignedInAdminAsync(host, client);
        await SignedInAdminAsync(host, client, "ikinci@test.local");

        using var refused = await SetActiveFreshAsync(client, token, me, activate: false);

        await AssertRefusedAsync(refused, "Kendi hesabınızı pasifleştiremezsiniz.");
        await AssertStillAdminAsync(client, token, me, connectionString);
    }

    [Fact]
    public async Task AnAdmin_CannotRemoveTheirOwnAdminRole_ButCanChangeTheirOthers()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (me, token) = await SignedInAdminAsync(host, client);
        await SignedInAdminAsync(host, client, "ikinci@test.local");

        using var refused = await UpdateFreshAsync(client, token, me, "Zeynep Yönetici", Operations, "Requester");

        await AssertRefusedAsync(refused, "Kendi Sistem Yöneticisi rolünüzü kaldıramazsınız.");
        await AssertStillAdminAsync(client, token, me, connectionString);

        using var allowed = await UpdateFreshAsync(client, token, me, "Zeynep Yönetici", Operations, "Admin", "ItUnitManager");
        allowed.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheLastActiveAdmin_CannotBeDeactivatedOrLoseTheRole_ByAnyone()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (admin, adminToken) = await SignedInAdminAsync(host, client);
        var (other, otherToken) = await SignedInAdminAsync(host, client, "ikinci@test.local");

        // the other admin leaves: "admin" is now the only active Admin, and "other" still holds a valid token.
        // Since review 0005 round 1 M-1 that token is refused before the last-admin rule is even reached, so no
        // API call can reach the rule any more: it is proven only in UserAdministrationRulesTests, and the handlers
        // keep the count as defense in depth. The concurrent test below proves the lock and the M-1 check.
        using (var left = await SetActiveFreshAsync(client, adminToken, other, activate: false))
        {
            left.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var deactivate = await SetActiveFreshAsync(client, otherToken, admin, activate: false);
        using var demote = await UpdateFreshAsync(client, otherToken, admin, "Zeynep Yönetici", Operations, "Requester");

        await AssertForbiddenAsync(deactivate);
        await AssertForbiddenAsync(demote);
        await AssertStillAdminAsync(client, adminToken, admin, connectionString);
    }

    [Fact]
    public async Task ADeactivatedAdmin_CannotReactivateThemselves_OrChangeAnyone_WithTheirStillValidToken()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (other, otherToken) = await SignedInAdminAsync(host, client, "ikinci@test.local");
        var target = await SeedNamedUserAsync(host, "Ayşe Yılmaz", "ayse@test.local", Accounting, "Requester");
        (await SetActiveFreshAsync(client, adminToken, other, activate: false)).Dispose();

        using var reactivate = await SetActiveAsync(client, otherToken, other, activate: true, await VersionOfAsync(client, adminToken, other));
        using var grant = await UpdateAsync(
            client, otherToken, target, EditBody("Ayşe Yılmaz", Accounting, ["Requester", "Admin"], await VersionOfAsync(client, adminToken, target)));

        await AssertForbiddenAsync(reactivate);
        await AssertForbiddenAsync(grant);
        using var otherNow = await GetJsonAsync(client, $"{UsersPath}/{other}", adminToken);
        otherNow.RootElement.GetProperty("isActive").GetBoolean().ShouldBeFalse();
        using var targetNow = await GetJsonAsync(client, $"{UsersPath}/{target}", adminToken);
        targetNow.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester"]);
        (await AuditOfAsync(connectionString, other)).Count.ShouldBe(1); // only the deactivation
        (await AuditOfAsync(connectionString, target)).ShouldBeEmpty();
    }

    [Fact]
    public async Task AnAdminWhoLostTheRole_CannotGiveItBackToThemselves()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var (other, otherToken) = await SignedInAdminAsync(host, client, "ikinci@test.local");
        (await UpdateFreshAsync(client, adminToken, other, "Zeynep Yönetici", Operations, "Requester")).StatusCode.ShouldBe(HttpStatusCode.OK);

        using var regrant = await UpdateAsync(
            client, otherToken, other, EditBody("Zeynep Yönetici", Operations, ["Requester", "Admin"], await VersionOfAsync(client, adminToken, other)));

        await AssertForbiddenAsync(regrant);
        using var otherNow = await GetJsonAsync(client, $"{UsersPath}/{other}", adminToken);
        otherNow.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldBe(["Requester"]);
        (await AuditOfAsync(connectionString, other)).Count.ShouldBe(1); // only the demotion
    }

    [Fact]
    public async Task TwoAdminsDeactivatingEachOtherAtOnce_LeaveAtLeastOneActiveAdmin()
    {
        for (var round = 0; round < 20; round++)
        {
            await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
            using var client = host.CreateHttpsClient();
            var (a, tokenA) = await SignedInAdminAsync(host, client, "a@test.local");
            var (b, tokenB) = await SignedInAdminAsync(host, client, "b@test.local");
            var versionA = await VersionOfAsync(client, tokenA, a);
            var versionB = await VersionOfAsync(client, tokenA, b);

            var responses = await Task.WhenAll(
                SetActiveAsync(client, tokenA, b, activate: false, versionB),
                SetActiveAsync(client, tokenB, a, activate: false, versionA));

            // Under the lock the first write wins; the loser is by then an inactive admin and is refused (M-1).
            responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1, $"round {round}");
            var loser = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
            loser.StatusCode.ShouldBe(HttpStatusCode.Forbidden, $"round {round}");
            (await CodeOf(loser)).ShouldBe("not_active_admin", $"round {round}");
            using var list = await GetJsonAsync(client, $"{UsersPath}?role=Admin&status=active", tokenA);
            list.RootElement.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(1, $"round {round}");
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string message)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await DetailOf(response)).ShouldBe(message);
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await DetailOf(response)).ShouldBe("Bu işlem için yetkiniz yok.");
    }

    private static async Task AssertStillAdminAsync(HttpClient client, string token, Guid id, string connectionString)
    {
        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", token);
        detail.RootElement.GetProperty("isActive").GetBoolean().ShouldBeTrue();
        detail.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()).ShouldContain("Admin");
        (await AuditOfAsync(connectionString, id)).ShouldBeEmpty();
    }
}
