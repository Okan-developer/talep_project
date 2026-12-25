using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0023, AC-1…AC-6 (R-1…R-6): the assignee, still staff of the request's unit, gives an "Atandı" request back to
/// its unit — who may, which requests, every refusal, simultaneous changes, the records and notifications it writes.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ReleaseRequestTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string UnitRequestReleased = "UnitRequestReleased";

    [Fact]
    public async Task TheAssignee_ReleasesAnAssignedRequest_ItReturnsToTheUnitUnassigned()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (systemStaffId, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var (selfId, managerStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var claimed = await RequestApi.CreateAsync(client, scene.Requester.Token, "Üstlenilen");
        var assigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanan");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);
        var byManagerStaff = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yönetici-personel");
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, claimed)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, assigned, scene.Bora.Id)).EnsureSuccessStatusCode();
        (await RequestApi.ClaimFreshAsync(client, systemStaff, system)).EnsureSuccessStatusCode();
        (await RequestApi.ClaimFreshAsync(client, managerStaff, byManagerStaff)).EnsureSuccessStatusCode();

        foreach (var (token, number) in new[]
        {
            (scene.Bora.Token, claimed), (scene.Bora.Token, assigned), (systemStaff, system), (managerStaff, byManagerStaff),
        })
        {
            using var response = await RequestApi.ReleaseFreshAsync(client, token, number);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(response);
            body.RootElement.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
            body.RootElement.GetProperty("assignee").ValueKind.ShouldBe(JsonValueKind.Null);
            body.RootElement.GetProperty("canRelease").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canClaim").GetBoolean().ShouldBeTrue(); // still staff of the unit: may claim again (G3)
        }

        systemStaffId.ShouldNotBe(selfId);
    }

    [Fact]
    public async Task AReleasedRequest_LeavesAssignedToMe_ReturnsToTheForwardedView_AndCanBeClaimedOrAssignedAgain()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        (await RequestApi.ReleaseFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        using (var mine = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Bora.Token))
        {
            RequestApi.NumbersOf(mine).ShouldNotContain(number);
        }

        foreach (var token in new[] { scene.Bora.Token, scene.Ayse.Token })
        {
            using var forwarded = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, token);
            RequestApi.NumbersOf(forwarded).ShouldContain(number);
        }

        // the releaser may claim it again, and the manager may assign it (R-2)
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        (await RequestApi.ReleaseFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        using var assignment = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id);
        assignment.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await AssigneeOf(assignment)).ShouldBe(scene.Ayse.Id);
    }

    [Theory]
    [InlineData("InProgress")]
    [InlineData("ForwardedToUnit")]
    [InlineData("Completed")]
    [InlineData("Cancelled")]
    public async Task ReleasingARequestThatIsNotAssigned_IsRefused_AndLeavesNoTrace(string status)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        // still Bora's, in another status (ForwardedToUnit with an assignee is test data the app never writes)
        await RequestApi.SetStatusAsync(connectionString, number, status);
        var version = await RequestApi.VersionOfAsync(client, scene.Bora.Token, number);
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var notificationsBefore = await NotificationApi.CountAllAsync(connectionString);

        using (var detail = await RequestApi.DetailAsync(client, scene.Bora.Token, number))
        {
            detail.RootElement.GetProperty("canRelease").GetBoolean().ShouldBeFalse();
        }

        using var refused = await RequestApi.ReleaseAsync(client, scene.Bora.Token, number, version);

        refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(refused, "status")).ShouldBe("Talep bu durumda bırakılamaz.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(notificationsBefore);
    }

    [Fact]
    public async Task UsersWhoAreNotTheAssignee_CannotRelease_AndNothingChanges()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Sena Sistem", "sena@test.local", RequestApi.ItSystem, "SystemStaff");
        var (_, managerStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var (_, departmentManager) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Müdür", "deniz@test.local", UserAdminApi.Accounting, "DepartmentManager");
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var unassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmamış");
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the request, is not its assignee: 403 (the unit's manager, a manager who is staff, the requester)
        foreach (var token in new[] { scene.Manager.Token, managerStaff, scene.Requester.Token })
        {
            using var forbidden = await RequestApi.ReleaseAsync(client, token, number, version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("release_not_allowed");
            (await UserAdminApi.DetailOf(forbidden)).ShouldBe("Bu talebi bırakma yetkiniz yok.");
        }

        // a forwarded, unassigned request has no assignee to release it: the unit's staff who see it are refused too
        using (var nobodys = await RequestApi.ReleaseFreshAsync(client, scene.Ayse.Token, unassigned))
        {
            nobodys.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(nobodys)).ShouldBe("release_not_allowed");
        }

        // does not see it: 404 (the unit's other staff, the other unit's staff and manager, the department manager,
        // the admin)
        foreach (var token in new[] { scene.Ayse.Token, systemStaff, scene.SystemManager.Token, departmentManager, admin })
        {
            using var hidden = await RequestApi.ReleaseAsync(client, token, number, version);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
        }

        // the assignee whose staff role was removed no longer sees it (plan 0010, Risk 4)
        await RequestApi.RemoveRoleAsync(host, scene.Bora.Id, "SoftwareStaff");
        using (var formerStaff = await RequestApi.ReleaseAsync(client, scene.Bora.Token, number, version))
        {
            formerStaff.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(formerStaff)).ShouldBe("request_not_found");
        }

        using var missing = await RequestApi.ReleaseAsync(client, scene.Manager.Token, "TLP-2026-999999", version);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task TheDetailOffersTheRelease_OnlyToTheAssignee_WhileAssigned()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        (await OffersRelease(client, scene.Bora.Token, number)).ShouldBeFalse(); // forwarded, unassigned
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        (await OffersRelease(client, scene.Bora.Token, number)).ShouldBeTrue();
        (await OffersRelease(client, scene.Manager.Token, number)).ShouldBeFalse();
        (await OffersRelease(client, scene.Requester.Token, number)).ShouldBeFalse();

        (await RequestApi.ChangeStatusFreshAsync(client, scene.Bora.Token, number, "inProgress")).EnsureSuccessStatusCode();

        (await OffersRelease(client, scene.Bora.Token, number)).ShouldBeFalse(); // İşlemde is not released (S2)
    }

    [Fact]
    public async Task AReleaseFromAScreenReadBeforeAChange_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        var staleVersion = await RequestApi.VersionOfAsync(client, scene.Bora.Token, number);
        await RequestApi.ScalarAsync<int>(
            connectionString, $"WITH changed AS (UPDATE requests.request SET title = title WHERE number = '{number}' RETURNING 1) SELECT count(*)::int FROM changed");
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ReleaseAsync(client, scene.Bora.Token, number, staleVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UserAdminApi.CodeOf(response)).ShouldBe("request_changed");
        (await UserAdminApi.DetailOf(response)).ShouldBe("Talep bu arada değişti. Güncel hâli gösteriliyor.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AReleaseWithoutAVersion_IsRefused()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ReleaseAsync(client, scene.Bora.Token, number, null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "version")).ShouldBe(ValidationMessages.RequiredField);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AReleaseAndAReassignmentAtOnce_OnlyOneIsApplied()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        for (var round = 0; round < 5; round++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yarış {round}");
            (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
            var version = await RequestApi.VersionOfAsync(client, scene.Bora.Token, number);

            var responses = await Task.WhenAll(
                RequestApi.ReleaseAsync(client, scene.Bora.Token, number, version),
                RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, version));

            // the loser is refused as changed (409), or — Bora, reassigned away — no longer sees it (404) (G4)
            responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
            responses.Single(r => r.StatusCode != HttpStatusCode.OK).StatusCode
                .ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.Conflict);
            var released = responses[0].StatusCode == HttpStatusCode.OK;
            (await RequestApi.ScalarAsync<string>(connectionString, $"SELECT status FROM requests.request WHERE number = '{number}'"))
                .ShouldBe(released ? "ForwardedToUnit" : "Assigned");
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind IN ('Released', 'Reassigned')"))
                .ShouldBe(1);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task AReleasePastTheVersionCheck_LosingToAReassignmentAtTheUpdate_IsRefused_AndWritesNothing()
    {
        // VERIFY F-1: both requests read the same version and pass the early check, then wait on the row in that order
        // (PostgreSQL grants a row lock first come, first served). The reassignment updates first; the release's
        // UPDATE then finds the row changed (xmin) and touches nothing. The lock makes it certain, not a matter of timing.
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Bora.Token, number);

        await using var blocker = new NpgsqlConnection(connectionString);
        await blocker.OpenAsync(ct);
        await using var hold = await blocker.BeginTransactionAsync(ct);
        await using (var lockRow = new NpgsqlCommand($"SELECT 1 FROM requests.request WHERE number = '{number}' FOR UPDATE", blocker, hold))
        {
            await lockRow.ExecuteNonQueryAsync(ct);
        }

        var reassignment = RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, version);
        await RequestApi.WaitForLockWaitersAsync(connectionString, 1, ct);
        var release = RequestApi.ReleaseAsync(client, scene.Bora.Token, number, version);
        await RequestApi.WaitForLockWaitersAsync(connectionString, 2, ct);
        await hold.CommitAsync(ct); // releases the row without changing it

        using var reassigned = await reassignment;
        using var refused = await release;
        reassigned.StatusCode.ShouldBe(HttpStatusCode.OK);
        refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UserAdminApi.CodeOf(refused)).ShouldBe("request_changed");
        (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT assignee_id FROM requests.request WHERE number = '{number}'"))
            .ShouldBe(scene.Ayse.Id);
        (await RequestApi.ScalarAsync<long>(
            connectionString,
            $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind = 'Released'"))
            .ShouldBe(0);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestReleased'")).ShouldBe(0);
        (await NotificationApi.OfRequestAsync(connectionString, number)).ShouldNotContain(n => n.Kind == UnitRequestReleased);
    }

    [Fact]
    public async Task Releasing_WritesAReleasedHistoryLineAndAuditEntry_ByTheReleaser()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        using var response = await RequestApi.ReleaseFreshAsync(client, scene.Bora.Token, number);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        var history = body.RootElement.GetProperty("history");
        history.GetArrayLength().ShouldBe(3);
        var line = history[2];
        line.GetProperty("kind").GetString().ShouldBe("released");
        line.GetProperty("status").GetString().ShouldBe("forwardedToUnit");
        line.GetProperty("actorName").GetString().ShouldBe(UnitScene.BoraName);

        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestReleased'")).ShouldBe(1);
        (await RequestApi.ScalarAsync<Guid>(connectionString, "SELECT actor_user_id FROM audit.audit_log WHERE action = 'RequestReleased'"))
            .ShouldBe(scene.Bora.Id);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log WHERE action = 'RequestReleased'"))
            .ShouldBe($"{number}: bırakıldı; durum assigned → forwardedToUnit");
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheRelease_ItsHistory_TheAuditEntry_AndTheNotifications()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<RequestReleased>, FailingSubscriber>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var notificationsBefore = await NotificationApi.CountAllAsync(connectionString);

        using var response = await RequestApi.ReleaseFreshAsync(client, scene.Bora.Token, number);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestReleased'")).ShouldBe(0);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(notificationsBefore);
    }

    [Fact]
    public async Task ARelease_NotifiesTheUnitsActiveManagers_OnlyThem()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var second = await UserAdminApi.SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Yönetici", "pasif@test.local", RequestApi.ItSoftware, "ItUnitManager");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        // manages BT Sistem and is staff of BT Yazılım: a manager of the system unit only
        var cross = await UserAdminApi.SeedNamedUserAsync(
            host, "Sistem Yöneticisi Yazılımcı", "capraz@test.local", RequestApi.ItSystem, "ItUnitManager", "SoftwareStaff");
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Sistem", "deniz@test.local", RequestApi.ItSystem, "SystemStaff");
        var software = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazılım talebi");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Sistem talebi");
        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, software)).EnsureSuccessStatusCode();
        (await RequestApi.ClaimFreshAsync(client, systemStaff, system)).EnsureSuccessStatusCode();
        var beforeRelease = (await NotificationApi.OfRequestAsync(connectionString, software)).Count;

        (await RequestApi.ReleaseFreshAsync(client, scene.Bora.Token, software)).EnsureSuccessStatusCode();
        (await RequestApi.ReleaseFreshAsync(client, systemStaff, system)).EnsureSuccessStatusCode();

        (await RecipientsOf(connectionString, software, UnitRequestReleased)).ShouldBe(Sorted(scene.Manager.Id, second));
        (await RecipientsOf(connectionString, system, UnitRequestReleased)).ShouldBe(Sorted(scene.SystemManager.Id, cross));
        var all = await NotificationApi.OfRequestAsync(connectionString, software);
        all.Where(n => n.Kind == UnitRequestReleased)
            .ShouldAllBe(n => n.ActorName == UnitScene.BoraName && n.RequestTitle == "Yazılım talebi" && !n.IsRead);

        // nobody else is told: not the requester, not the unit's other staff, not the releaser (S7)
        all.Count.ShouldBe(beforeRelease + 2);
    }

    [Fact]
    public async Task ARelease_ByAManagerWhoIsStaff_TellsTheOtherManagers_NotThemselves()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (selfId, managerStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.ClaimFreshAsync(client, managerStaff, number)).EnsureSuccessStatusCode();

        (await RequestApi.ReleaseFreshAsync(client, managerStaff, number)).EnsureSuccessStatusCode();

        (await RecipientsOf(connectionString, number, UnitRequestReleased)).ShouldBe([scene.Manager.Id]);
        (await NotificationApi.OfRequestAsync(connectionString, number))
            .ShouldNotContain(n => n.RecipientId == selfId && n.Kind == UnitRequestReleased);
    }

    private static async Task<bool> OffersRelease(HttpClient client, string token, string number)
    {
        using var detail = await RequestApi.DetailAsync(client, token, number);
        return detail.RootElement.GetProperty("canRelease").GetBoolean();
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

    private static async Task<Guid[]> RecipientsOf(string connectionString, string number, string kind) =>
        (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.Kind == kind).Select(n => n.RecipientId).Order().ToArray();

    private static Guid[] Sorted(params Guid[] ids) => ids.Order().ToArray();

    private sealed class FailingSubscriber : IDomainEventSubscriber<RequestReleased>
    {
        public Task HandleAsync(RequestReleased domainEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("test failure after the audit entry");
    }
}
