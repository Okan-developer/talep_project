using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0020, AC-1…AC-7 (R-1…R-7): a staff member of the request's unit claims a forwarded, unassigned request —
/// who may, which requests, every refusal, the records and notifications it writes, and what the screens show.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ClaimRequestTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string NewRequestInUnit = "NewRequestInUnit";

    [Fact]
    public async Task UnitStaff_ClaimAForwardedRequest_ItBecomesAssignedToThem()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (systemStaffId, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var software = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        using (var response = await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, software))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(response);
            body.RootElement.GetProperty("status").GetString().ShouldBe("assigned");
            body.RootElement.GetProperty("assignee").GetProperty("id").GetGuid().ShouldBe(scene.Bora.Id);
            body.RootElement.GetProperty("assignee").GetProperty("name").GetString().ShouldBe(UnitScene.BoraName);
            body.RootElement.GetProperty("canClaim").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeTrue();
        }

        using (var response = await RequestApi.ClaimFreshAsync(client, systemStaff, system))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(response);
            body.RootElement.GetProperty("status").GetString().ShouldBe("assigned");
            body.RootElement.GetProperty("assignee").GetProperty("id").GetGuid().ShouldBe(systemStaffId);
        }
    }

    [Fact]
    public async Task AManagerWhoIsStaff_AndARequesterWhoIsStaff_CanClaim()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (selfId, selfToken) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var forManager = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var borasOwn = await RequestApi.CreateAsync(client, scene.Bora.Token, "Kendi talebim");

        using (var response = await RequestApi.ClaimFreshAsync(client, selfToken, forManager))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await AssigneeOf(response)).ShouldBe(selfId);
        }

        using (var response = await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, borasOwn))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await AssigneeOf(response)).ShouldBe(scene.Bora.Id);
        }
    }

    [Fact]
    public async Task StaffOfBothUnits_AndAManagerOfOneUnitWhoIsStaffOfTheOther_ClaimWhereTheyAreStaff()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (bothId, both) = await RequestApi.SignedInNamedAsync(
            host, client, "İki Birim", "iki@test.local", RequestApi.ItSoftware, "SoftwareStaff", "SystemStaff");
        var (crossId, cross) = await RequestApi.SignedInNamedAsync(
            host, client, "Sistem Yöneticisi Yazılımcı", "capraz@test.local", RequestApi.ItSystem, "ItUnitManager", "SoftwareStaff");

        var software = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazılım 1");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Sistem 1");
        var softwareForCross = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazılım 2");
        var systemForCross = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Sistem 2");

        using (var response = await RequestApi.ClaimFreshAsync(client, both, software))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await AssigneeOf(response)).ShouldBe(bothId);
        }

        using (var response = await RequestApi.ClaimFreshAsync(client, both, system))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await AssigneeOf(response)).ShouldBe(bothId);
        }

        using (var response = await RequestApi.ClaimFreshAsync(client, cross, softwareForCross))
        {
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await AssigneeOf(response)).ShouldBe(crossId);
        }

        // manages BT Sistem, is not its staff: sees the request, may not claim it
        using var refused = await RequestApi.ClaimFreshAsync(client, cross, systemForCross);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await UserAdminApi.CodeOf(refused)).ShouldBe("assignment_not_allowed");
    }

    [Theory]
    [InlineData("PendingApproval", false)]
    [InlineData("Assigned", true)]
    [InlineData("InProgress", true)]
    [InlineData("Completed", true)]
    [InlineData("Cancelled", false)]
    public async Task ClaimingAnAssignedOrNotForwardedRequest_IsRefused_AndLeavesNoTrace(string status, bool assigned)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, managerStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        await RequestApi.SetStatusAsync(connectionString, number, status);
        if (assigned)
        {
            await RequestApi.SetAssigneeAsync(connectionString, number, scene.Ayse.Id);
        }

        var version = await RequestApi.VersionOfAsync(client, managerStaff, number);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using (var detail = await RequestApi.DetailAsync(client, managerStaff, number))
        {
            detail.RootElement.GetProperty("canClaim").GetBoolean().ShouldBeFalse();
        }

        // staff who does not see it: like a missing request (BR-17)
        using (var hidden = await RequestApi.ClaimAsync(client, scene.Bora.Token, number, version))
        {
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
        }

        // staff who sees it (also the unit's manager): the status refuses it
        using var refused = await RequestApi.ClaimAsync(client, managerStaff, number, version);
        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(refused, "status")).ShouldBe("Talep bu durumda üstlenilemez.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task UsersWhoAreNotStaffOfTheUnit_CannotClaim_AndNothingChanges()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var version = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the request, is not staff of its unit: 403 (the unit's manager only, the requester)
        foreach (var token in new[] { scene.Manager.Token, scene.Requester.Token })
        {
            using (var detail = await RequestApi.DetailAsync(client, token, number))
            {
                detail.RootElement.GetProperty("canClaim").GetBoolean().ShouldBeFalse();
            }

            using var forbidden = await RequestApi.ClaimAsync(client, token, number, version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("assignment_not_allowed");
            (await UserAdminApi.DetailOf(forbidden)).ShouldBe("Bu talebi atama yetkiniz yok.");
        }

        // does not see it: 404 (the other unit's staff and manager, staff whose role was removed, the department
        // manager, the admin)
        foreach (var token in new[] { systemStaff, scene.SystemManager.Token, scene.Ayse.Token, departmentManager, admin })
        {
            using var hidden = await RequestApi.ClaimAsync(client, token, number, version);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
        }

        using var missing = await RequestApi.ClaimAsync(client, scene.Bora.Token, "TLP-2026-999999", version);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AClaimFromAScreenReadBeforeAChange_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var staleVersion = await RequestApi.VersionOfAsync(client, scene.Bora.Token, number);
        await RequestApi.ScalarAsync<int>(
            connectionString, $"WITH changed AS (UPDATE requests.request SET title = title WHERE number = '{number}' RETURNING 1) SELECT count(*)::int FROM changed");
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ClaimAsync(client, scene.Bora.Token, number, staleVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UserAdminApi.CodeOf(response)).ShouldBe("request_changed");
        (await UserAdminApi.DetailOf(response)).ShouldBe("Talep bu arada değişti. Güncel hâli gösteriliyor.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AClaimWithoutAVersion_IsRefused()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ClaimAsync(client, scene.Bora.Token, number, null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "version")).ShouldBe(ValidationMessages.RequiredField);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task TwoStaffClaimingAtOnce_OnlyOneWins_WithOneHistoryLineAndOneAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        for (var round = 0; round < 5; round++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yarış {round}");
            var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);

            var responses = await Task.WhenAll(
                RequestApi.ClaimAsync(client, scene.Ayse.Token, number, version),
                RequestApi.ClaimAsync(client, scene.Bora.Token, number, version));

            // the loser no longer sees it (404), or both passed the visibility check at once (409) (G1)
            responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
            var loser = responses.Single(r => r.StatusCode != HttpStatusCode.OK);
            loser.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
            var winner = responses[0].StatusCode == HttpStatusCode.OK ? scene.Ayse.Id : scene.Bora.Id;
            (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT assignee_id FROM requests.request WHERE number = '{number}'"))
                .ShouldBe(winner);
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind = 'Assigned'"))
                .ShouldBe(1);
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM audit.audit_log a JOIN requests.request r ON r.id = a.subject_id WHERE r.number = '{number}' AND a.action = 'RequestAssigned'"))
                .ShouldBe(1);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task Claiming_WritesAnAssignmentHistoryLineAndAuditEntry_ByTheClaimer()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        using var response = await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        var history = body.RootElement.GetProperty("history");
        history.GetArrayLength().ShouldBe(2);
        var line = history[1];
        line.GetProperty("kind").GetString().ShouldBe("assigned");
        line.GetProperty("status").GetString().ShouldBe("assigned");
        line.GetProperty("actorName").GetString().ShouldBe(UnitScene.BoraName);
        line.GetProperty("assigneeName").GetString().ShouldBe(UnitScene.BoraName);

        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestAssigned'")).ShouldBe(1);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT actor_user_id FROM audit.audit_log WHERE action = 'RequestAssigned'"))
            .ShouldBe(scene.Bora.Id);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log WHERE action = 'RequestAssigned'"))
            .ShouldBe($"{number}: atanan — → {UnitScene.BoraName} ({scene.Bora.Id}); durum forwardedToUnit → assigned");
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheClaim_ItsHistory_AndTheAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<RequestAssigned>, FailingSubscriber>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var notificationsBefore = await NotificationApi.CountAllAsync(connectionString);

        using var response = await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestAssigned'")).ShouldBe(0);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(notificationsBefore);
    }

    [Fact]
    public async Task AClaim_NotifiesTheRequesterAndTheUnitManager_WithTheClaimersName()
    {
        // Spec 0021 (G6): the unit's manager is told of the claim too; the requester's notice is as spec 0020 has it
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        var ofTheClaim = (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.Kind != NewRequestInUnit).ToList();
        ofTheClaim.Select(n => (n.RecipientId, n.Kind)).ShouldBe(
            [(scene.Requester.Id, "YourRequestAssigned"), (scene.Manager.Id, "UnitRequestClaimed")], ignoreOrder: true);
        ofTheClaim.ShouldAllBe(n => n.ActorName == UnitScene.BoraName);
    }

    [Fact]
    public async Task AClaimOfTheirOwnRequest_NotifiesOnlyTheUnitManager()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Bora.Token, "Kendi talebim");

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        // Spec 0021, R-4 (G6): requester and claimer are one, so only the unit's manager is told
        (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.Kind != NewRequestInUnit)
            .Select(n => (n.RecipientId, n.Kind)).ShouldBe([(scene.Manager.Id, "UnitRequestClaimed")]);
    }

    [Fact]
    public async Task TheDetailOffersTheClaim_OnlyToWhoMayClaimNow()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, managerStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        (await Offers(client, scene.Ayse.Token, number)).ShouldBe((true, false));
        (await Offers(client, scene.Bora.Token, number)).ShouldBe((true, false));
        (await Offers(client, managerStaff, number)).ShouldBe((true, true));
        (await Offers(client, scene.Manager.Token, number)).ShouldBe((false, true));
        (await Offers(client, scene.Requester.Token, number)).ShouldBe((false, false));

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        (await Offers(client, scene.Bora.Token, number)).ShouldBe((false, false));
        (await Offers(client, managerStaff, number)).ShouldBe((false, true));
    }

    [Fact]
    public async Task AClaimedRequest_IsAssignedToMe_AndLeavesTheForwardedView()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        using (var forwarded = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Bora.Token))
        {
            RequestApi.NumbersOf(forwarded).ShouldContain(number);
        }

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        using (var mine = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token))
        {
            RequestApi.NumbersOf(mine).ShouldBe([number]);
        }

        foreach (var token in new[] { scene.Bora.Token, scene.Ayse.Token })
        {
            using var forwarded = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, token);
            RequestApi.NumbersOf(forwarded).ShouldNotContain(number);
        }
    }

    private static async Task<(bool CanClaim, bool CanAssign)> Offers(HttpClient client, string token, string number)
    {
        using var detail = await RequestApi.DetailAsync(client, token, number);
        return (detail.RootElement.GetProperty("canClaim").GetBoolean(), detail.RootElement.GetProperty("canAssign").GetBoolean());
    }

    private static async Task<Guid> AssigneeOf(HttpResponseMessage response)
    {
        using var body = await RequestApi.JsonOf(response);
        return body.RootElement.GetProperty("assignee").GetProperty("id").GetGuid();
    }

    private static async Task<string?> ErrorOf(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").TryGetProperty(field, out var messages) ? messages[0].GetString() : null;
    }

    private sealed class FailingSubscriber : IDomainEventSubscriber<RequestAssigned>
    {
        public Task HandleAsync(RequestAssigned domainEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("test failure after the audit entry");
    }
}
