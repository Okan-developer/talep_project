using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0011, AC-3…AC-7 (R-2…R-5, R-7): the assignee moves the work on, and every refusal.</summary>
[Trait("Category", "Integration")]
public sealed class ChangeStatusTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheAssignee_StartsTheWork_ThenCompletesIt_WithHistoryAndAudit_SeenByEveryone()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using (var assigned = await RequestApi.DetailAsync(client, scene.Ayse.Token, number))
        {
            assigned.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeTrue();
            assigned.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeFalse();
        }

        using (var started = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress"))
        {
            started.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(started);
            body.RootElement.GetProperty("status").GetString().ShouldBe("inProgress");
            body.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeTrue();
            var history = body.RootElement.GetProperty("history");
            var line = history[history.GetArrayLength() - 1];
            line.GetProperty("kind").GetString().ShouldBe("started");
            line.GetProperty("actorName").GetString().ShouldBe(UnitScene.AyseName);
            line.GetProperty("status").GetString().ShouldBe("inProgress");
        }

        using (var unit = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token))
        {
            unit.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("inProgress");
        }

        using (var mine = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token))
        {
            mine.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("inProgress");
        }

        using (var completed = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed"))
        {
            completed.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(completed);
            body.RootElement.GetProperty("status").GetString().ShouldBe("completed");
            body.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            body.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeFalse();
        }

        // the completed request stays on the assignee's list (Q6)
        using (var mine = await UserAdminApi.GetJsonAsync(client, RequestApi.AssignedPath, scene.Ayse.Token))
        {
            RequestApi.NumbersOf(mine).ShouldBe([number]);
            mine.RootElement.GetProperty("items")[0].GetProperty("status").GetString().ShouldBe("completed");
        }

        // the requester and the manager see the status and the lines, never the actions (R-7)
        foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token })
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            detail.RootElement.GetProperty("status").GetString().ShouldBe("completed");
            detail.RootElement.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("kind").GetString())
                .ShouldBe(["created", "assigned", "started", "completed"]);
            detail.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeFalse();
        }

        var requestId = await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT id FROM requests.request WHERE number = '{number}'");
        (await RequestApi.ScalarAsync<string>(
            connectionString,
            $"SELECT string_agg(details, ' | ' ORDER BY occurred_at) FROM audit.audit_log WHERE subject_id = '{requestId}' AND action = 'RequestStatusChanged' AND actor_user_id = '{scene.Ayse.Id}'"))
            .ShouldBe($"{number}: durum assigned → inProgress | {number}: durum inProgress → completed");
        (await RequestApi.ScalarAsync<long>(
            connectionString,
            $"SELECT count(*) FROM audit.audit_log WHERE action = 'RequestStatusChanged' AND actor_user_id = '{scene.Ayse.Id}'"))
            .ShouldBe(2);
    }

    [Theory]
    [InlineData("Assigned", "completed")]
    [InlineData("Assigned", "assigned")]
    [InlineData("InProgress", "inProgress")]
    [InlineData("InProgress", "assigned")]
    [InlineData("Completed", "inProgress")]
    [InlineData("Completed", "completed")]
    [InlineData("ForwardedToUnit", "inProgress")]
    [InlineData("AwaitingInformation", "inProgress")]
    [InlineData("Closed", "completed")]
    [InlineData("Cancelled", "inProgress")]
    public async Task AMoveOutsideTheTwoSteps_IsRefusedInTurkish_AndChangesNothing(string status, string target)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.SetStatusAsync(connectionString, number, status);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, target);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "status")).ShouldBe("Talep bu durumda bu işlem yapılamaz.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AStatusThatIsNotAContractName_OrMissingFields_IsAFieldError()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        foreach (var wrong in new[] { "InProgress", "1", "işlemde" })
        {
            using var response = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, wrong, version);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(response, "status")).ShouldBe("Geçerli bir seçim yapın.");
        }

        using var empty = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, null, null);
        empty.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(empty, "status")).ShouldBe("Bu alan zorunludur.");
        (await ErrorOf(empty, "version")).ShouldBe("Bu alan zorunludur.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task UsersWhoAreNotTheAssignee_AreRefused_AndNothingChanges()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the request, is not its assignee: 403 (the requester, the unit's manager)
        foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token })
        {
            using var forbidden = await RequestApi.ChangeStatusAsync(client, token, number, "inProgress", version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("status_change_not_allowed");
        }

        // does not see it: 404 like a missing request (another staff member, the other unit's manager, the admin)
        foreach (var token in new[] { scene.Bora.Token, scene.SystemManager.Token, admin })
        {
            using var hidden = await RequestApi.ChangeStatusAsync(client, token, number, "inProgress", version);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
        }

        using var missing = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, "TLP-2026-999999", "inProgress", version);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);

        // nor do they get the actions: in both workable statuses the detail offers them none (AC-7; VERIFY V-1)
        await NoActionsForAsync(client, number, scene.Requester.Token, scene.Manager.Token);
        (await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", version)).EnsureSuccessStatusCode();
        await NoActionsForAsync(client, number, scene.Requester.Token, scene.Manager.Token);
    }

    private static async Task NoActionsForAsync(HttpClient client, string number, params string[] tokens)
    {
        foreach (var token in tokens)
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            detail.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canComplete").GetBoolean().ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Staff_CannotStartForwarded()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number); // sees it (spec 0018, R-1)
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the forwarded request, is not its assignee: 403 (spec 0018, R-5; BR-12)
        foreach (var status in new[] { "inProgress", "completed" })
        {
            using var forbidden = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, status, version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("status_change_not_allowed");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task TheFormerAssignee_AndAnAssigneeWhoLostTheStaffRole_GetNotFound()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var reassigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yeniden atanan");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var aysesVersion = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, reassigned);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, reassigned, scene.Bora.Id)).EnsureSuccessStatusCode();

        using (var former = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, reassigned, "inProgress", aysesVersion))
        {
            former.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var borasRequest = await RequestApi.CreateAsync(client, scene.Requester.Token, "Bora'nın");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, borasRequest, scene.Bora.Id)).EnsureSuccessStatusCode();
        var borasVersion = await RequestApi.VersionOfAsync(client, scene.Bora.Token, borasRequest);
        var before = await RequestApi.FootprintAsync(connectionString, borasRequest);
        await RequestApi.RemoveRoleAsync(host, scene.Bora.Id, "SoftwareStaff");

        using var lost = await RequestApi.ChangeStatusAsync(client, scene.Bora.Token, borasRequest, "inProgress", borasVersion);
        lost.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, borasRequest)).ShouldBe(before);
    }

    [Fact]
    public async Task ARequesterWhoIsAlsoTheAssignee_MovesTheirOwnRequest()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var own = await RequestApi.CreateAsync(client, scene.Ayse.Token, "Ayşe'nin kendi talebi");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, own, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using var started = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, own, "inProgress");

        started.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AManagerWithTheStaffRole_HasBothActions_OnTheirOwnAssignment()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (selfId, selfToken) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, selfToken, number, selfId)).EnsureSuccessStatusCode();

        using (var detail = await RequestApi.DetailAsync(client, selfToken, number))
        {
            detail.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeTrue();
            detail.RootElement.GetProperty("canStartWork").GetBoolean().ShouldBeTrue();
        }

        using var started = await RequestApi.ChangeStatusFreshAsync(client, selfToken, number, "inProgress");
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ACompletedRequest_CannotBeAssigned()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress")).EnsureSuccessStatusCode();
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed")).EnsureSuccessStatusCode();

        using (var detail = await RequestApi.DetailAsync(client, scene.Manager.Token, number))
        {
            detail.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeFalse();
        }

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheStatus_ItsHistory_AndTheAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<RequestStatusChanged>, FailingSubscriber>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestStatusChanged' AND details LIKE '%→ inProgress'")).ShouldBe(0);
    }

    private static async Task<string?> ErrorOf(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").TryGetProperty(field, out var messages) ? messages[0].GetString() : null;
    }

    private sealed class FailingSubscriber : IDomainEventSubscriber<RequestStatusChanged>
    {
        public Task HandleAsync(RequestStatusChanged domainEvent, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("test failure after the audit entry");
    }
}
