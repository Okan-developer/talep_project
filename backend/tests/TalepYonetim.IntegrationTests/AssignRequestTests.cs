using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0010, AC-3…AC-6 (R-4…R-6): assigning, reassigning, the people offered, and every refusal.</summary>
[Trait("Category", "Integration")]
public sealed class AssignRequestTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Assigning_MakesItAssigned_ShowsTheAssignee_AndWritesHistoryAndAudit()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.GetProperty("status").GetString().ShouldBe("assigned");
        body.RootElement.GetProperty("assignee").GetProperty("id").GetGuid().ShouldBe(scene.Ayse.Id);
        body.RootElement.GetProperty("assignee").GetProperty("name").GetString().ShouldBe(UnitScene.AyseName);
        body.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeTrue();
        var line = body.RootElement.GetProperty("history")[1];
        line.GetProperty("kind").GetString().ShouldBe("assigned");
        line.GetProperty("assigneeName").GetString().ShouldBe(UnitScene.AyseName);
        line.GetProperty("actorName").GetString().ShouldBe(UnitScene.ManagerName);
        line.GetProperty("status").GetString().ShouldBe("assigned");

        var requestId = await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT id FROM requests.request WHERE number = '{number}'");
        (await RequestApi.ScalarAsync<string>(connectionString, $"SELECT action FROM audit.audit_log WHERE subject_id = '{requestId}' ORDER BY occurred_at DESC LIMIT 1"))
            .ShouldBe("RequestAssigned");
        (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT actor_user_id FROM audit.audit_log WHERE action = 'RequestAssigned'"))
            .ShouldBe(scene.Manager.Id);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log WHERE action = 'RequestAssigned'"))
            .ShouldBe($"{number}: atanan — → {UnitScene.AyseName} ({scene.Ayse.Id}); durum forwardedToUnit → assigned");

        using var page = await UserAdminApi.GetJsonAsync(client, RequestApi.UnitPath, scene.Manager.Token);
        var row = page.RootElement.GetProperty("items")[0];
        row.GetProperty("assigneeName").GetString().ShouldBe(UnitScene.AyseName);
        row.GetProperty("status").GetString().ShouldBe("assigned");
    }

    [Fact]
    public async Task TheStaffOffered_AreTheUnitsActiveStaff_InTurkishOrder_SameNamesByEmail()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var cem = await UserAdminApi.SeedNamedUserAsync(host, "Cem Demir", "cem@test.local", UserAdminApi.Finance, "SoftwareStaff");
        var cagla = await UserAdminApi.SeedNamedUserAsync(host, "Çağla Er", "cagla@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var ayseTwin = await UserAdminApi.SeedNamedUserAsync(host, UnitScene.AyseName, "aaa.ayse@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var both = await UserAdminApi.SeedNamedUserAsync(host, "İki Rollü", "iki@test.local", RequestApi.ItSystem, "SoftwareStaff", "SystemStaff");
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Personel", "pasif@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        await UserAdminApi.SeedNamedUserAsync(host, "Sistem Personeli", "sistem@test.local", RequestApi.ItSystem, "SystemStaff");
        // names whose Turkish order differs from byte order and from the database default: Z < Ç/İ/Ö/Ş in
        // bytes, I before İ only in Turkish (VERIFY 0010, V-1)
        var zeynep = await UserAdminApi.SeedNamedUserAsync(host, "Zeynep Ak", "zeynep@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var omer = await UserAdminApi.SeedNamedUserAsync(host, "Ömer Can", "omer@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var sule = await UserAdminApi.SeedNamedUserAsync(host, "Şule Er", "sule@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        var ilgin = await UserAdminApi.SeedNamedUserAsync(host, "Ilgın Su", "ilgin@test.local", RequestApi.ItSoftware, "SoftwareStaff");

        using var staff = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.RequestsPath}/{number}/assignable-staff", scene.Manager.Token);

        var people = staff.RootElement.EnumerateArray()
            .Select(p => (p.GetProperty("id").GetGuid(), p.GetProperty("fullName").GetString(), p.GetProperty("email").GetString()))
            .ToArray();
        people.Select(p => p.Item1).ShouldBe([ayseTwin, scene.Ayse.Id, scene.Bora.Id, cem, cagla, ilgin, both, omer, sule, zeynep]);
        people[0].Item3.ShouldBe("aaa.ayse@test.local");
        people[1].Item3.ShouldBe("ayse@test.local");
    }

    [Fact]
    public async Task AUnitWithoutActiveStaff_OffersNoOne()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        using var staff = await UserAdminApi.GetJsonAsync(client, $"{RequestApi.RequestsPath}/{number}/assignable-staff", scene.SystemManager.Token);

        staff.RootElement.GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task ReassigningAnAssignedRequest_KeepsItAssigned_AndRecordsBothNames()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.GetProperty("status").GetString().ShouldBe("assigned");
        body.RootElement.GetProperty("assignee").GetProperty("id").GetGuid().ShouldBe(scene.Bora.Id);
        var line = body.RootElement.GetProperty("history")[2];
        line.GetProperty("kind").GetString().ShouldBe("reassigned");
        line.GetProperty("previousAssigneeName").GetString().ShouldBe(UnitScene.AyseName);
        line.GetProperty("assigneeName").GetString().ShouldBe(UnitScene.BoraName);
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log WHERE action = 'RequestAssigned' ORDER BY occurred_at DESC LIMIT 1"))
            .ShouldBe($"{number}: atanan {UnitScene.AyseName} ({scene.Ayse.Id}) → {UnitScene.BoraName} ({scene.Bora.Id}); durum assigned → assigned");
    }

    [Fact]
    public async Task ReassigningARequestInProgress_TakesItBackToAssigned()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        await RequestApi.SetStatusAsync(connectionString, number, "InProgress");
        await RequestApi.SetAssigneeAsync(connectionString, number, scene.Ayse.Id);

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.GetProperty("status").GetString().ShouldBe("assigned");
        body.RootElement.GetProperty("history")[1].GetProperty("kind").GetString().ShouldBe("reassigned");
        (await RequestApi.ScalarAsync<string>(connectionString, "SELECT details FROM audit.audit_log WHERE action = 'RequestAssigned'"))
            .ShouldEndWith("durum inProgress → assigned");
    }

    [Fact]
    public async Task ReassigningToTheCurrentAssignee_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "assigneeId")).ShouldBe("Talep zaten bu kişiye atanmış.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Theory]
    [InlineData("PendingApproval")]
    [InlineData("AwaitingInformation")]
    [InlineData("Completed")]
    [InlineData("Closed")]
    [InlineData("Rejected")]
    [InlineData("Cancelled")]
    public async Task OtherStatuses_HideTheAssignment_AndRefuseIt(string status)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        await RequestApi.SetStatusAsync(connectionString, number, status);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using (var detail = await RequestApi.DetailAsync(client, scene.Manager.Token, number))
        {
            detail.RootElement.GetProperty("canAssign").GetBoolean().ShouldBeFalse();
        }

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "status")).ShouldBe("Talep bu durumda atanamaz.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task UsersWhoMayNotAssign_AreRefused_AndNothingChanges()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the request, may not assign it: 403 (the requester, the assigned staff member)
        foreach (var token in new[] { scene.Requester.Token, scene.Ayse.Token })
        {
            using var forbidden = await RequestApi.AssignAsync(client, token, number, scene.Bora.Id, version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("assignment_not_allowed");
            using var staff = await RequestApi.GetAsync(client, token, $"{RequestApi.RequestsPath}/{number}/assignable-staff");
            staff.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        // does not see it: 404 like a missing request (the other unit's manager, staff not assigned, the admin)
        foreach (var token in new[] { scene.SystemManager.Token, scene.Bora.Token, admin })
        {
            using var hidden = await RequestApi.AssignAsync(client, token, number, scene.Bora.Id, version);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
            using var staff = await RequestApi.GetAsync(client, token, $"{RequestApi.RequestsPath}/{number}/assignable-staff");
            staff.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var missing = await RequestApi.AssignAsync(client, scene.Manager.Token, "TLP-2026-999999", scene.Bora.Id, version);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task Staff_CannotAssignForwarded_403_NothingChanges()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number); // sees it (spec 0018, R-1)
        var before = await RequestApi.FootprintAsync(connectionString, number);

        // sees the forwarded request, may not assign it, not even to themselves: 403 (spec 0018, R-5; BR-11)
        foreach (var assignee in new[] { scene.Ayse.Id, scene.Bora.Id })
        {
            using var forbidden = await RequestApi.AssignAsync(client, scene.Ayse.Token, number, assignee, version);
            forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(forbidden)).ShouldBe("assignment_not_allowed");
        }

        using var staff = await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.RequestsPath}/{number}/assignable-staff");
        staff.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task PeopleWhoAreNotActiveStaffOfTheUnit_CannotBeAssigned()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Personel", "pasif@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        var otherUnit = await UserAdminApi.SeedNamedUserAsync(host, "Sistem Personeli", "sistem@test.local", RequestApi.ItSystem, "SystemStaff");
        var before = await RequestApi.FootprintAsync(connectionString, number);

        foreach (var person in new[] { passive, otherUnit, scene.Manager.Id, scene.Requester.Id, Guid.CreateVersion7() })
        {
            using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, person);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(response, "assigneeId")).ShouldBe("Seçilen kişi bu talebe atanamaz.");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task AStaffMemberDeactivatedAfterTheListWasRead_IsRefused_AndLeavesTheList()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var staffPath = $"{RequestApi.RequestsPath}/{number}/assignable-staff";
        using (var offered = await UserAdminApi.GetJsonAsync(client, staffPath, scene.Manager.Token))
        {
            offered.RootElement.EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ShouldContain(scene.Bora.Id);
        }

        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Bora.Id, isActive: false);

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "assigneeId")).ShouldBe("Seçilen kişi bu talebe atanamaz.");
        using var refreshed = await UserAdminApi.GetJsonAsync(client, staffPath, scene.Manager.Token);
        refreshed.RootElement.EnumerateArray().Select(p => p.GetProperty("id").GetGuid()).ShouldBe([scene.Ayse.Id]);
    }

    [Fact]
    public async Task AnAssignmentWithoutAPersonOrAVersion_IsRefused()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        using var response = await RequestApi.AssignAsync(client, scene.Manager.Token, number, null, null);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorOf(response, "assigneeId")).ShouldBe(ValidationMessages.RequiredField);
        (await ErrorOf(response, "version")).ShouldBe(ValidationMessages.RequiredField);
    }

    [Fact]
    public async Task AManagerAssignsTheirOwnRequest_AndAssignsThemselvesOnlyWithTheStaffRole()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var own = await RequestApi.CreateAsync(client, scene.Manager.Token);
        var (selfId, selfToken) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, own, scene.Ayse.Id)).StatusCode.ShouldBe(HttpStatusCode.OK);
        var other = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, other, scene.Manager.Id)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await RequestApi.AssignFreshAsync(client, selfToken, other, selfId)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheAssignment_ItsHistory_AndTheAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<RequestAssigned>, FailingSubscriber>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestAssigned'")).ShouldBe(0);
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
