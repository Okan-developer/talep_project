using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using TalepYonetim.Catalog.Contracts;
using TalepYonetim.Notifications.Contracts;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0015, AC-1…AC-3, AC-5 (the previous assignee) and AC-10: which request events notify whom, with what, and
/// that a notification lives and dies with the operation that caused it. Spec 0019, AC-1…AC-6: a request forwarded to
/// its unit also notifies the unit's active staff.
/// </summary>
[Trait("Category", "Integration")]
public sealed class NotificationEventTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string NewRequestInUnit = "NewRequestInUnit";
    private const string AssignedToYou = "AssignedToYou";
    private const string YourRequestAssigned = "YourRequestAssigned";
    private const string ReassignedAway = "ReassignedAway";
    private const string YourRequestInProgress = "YourRequestInProgress";
    private const string YourRequestCompleted = "YourRequestCompleted";

    [Fact]
    public async Task ARequestForwardedToTheUnit_NotifiesItsActiveManagers_NotTheOtherUnits_NorAPassiveOne()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var second = await UserAdminApi.SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Yönetici", "pasif@test.local", RequestApi.ItSoftware, "ItUnitManager");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);

        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazıcı arızası");

        (await NotificationApi.RecipientsOfAsync(connectionString, number))
            .ShouldBe(Sorted(
                (scene.Manager.Id, NewRequestInUnit),
                (second, NewRequestInUnit),
                (scene.Ayse.Id, NewRequestInUnit), // spec 0019, R-1: the unit's active staff too
                (scene.Bora.Id, NewRequestInUnit)));
        var stored = (await NotificationApi.OfRequestAsync(connectionString, number))[0];
        stored.RequestTitle.ShouldBe("Yazıcı arızası");
        stored.ActorName.ShouldBe(UnitScene.RequesterName);
        stored.IsRead.ShouldBeFalse();
    }

    [Fact]
    public async Task ARequestCreatedByAManagerOfItsUnit_LeavesThatManagerOut()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var second = await UserAdminApi.SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");

        var number = await RequestApi.CreateAsync(client, scene.Manager.Token);

        (await NotificationApi.RecipientsOfAsync(connectionString, number))
            .ShouldBe(Sorted((second, NewRequestInUnit), (scene.Ayse.Id, NewRequestInUnit), (scene.Bora.Id, NewRequestInUnit))); // + staff, spec 0019
    }

    [Fact]
    public async Task ARequestCreatedAwaitingApproval_NotifiesNobody()
    {
        // Today the API cannot create a request that awaits approval (spec 0004): the event is published as the
        // creating transaction would, with a forwarded one beside it to show the path writes at all.
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        await PublishCreatedAsync(host, connectionString, "TLP-2026-900001", "pendingApproval", scene.Requester.Id);
        await PublishCreatedAsync(host, connectionString, "TLP-2026-900002", "forwardedToUnit", scene.Requester.Id);

        (await NotificationApi.OfRequestAsync(connectionString, "TLP-2026-900001")).ShouldBeEmpty();
        (await NotificationApi.RecipientsOfAsync(connectionString, "TLP-2026-900002")).ShouldBe(Sorted(
            (scene.Manager.Id, NewRequestInUnit), (scene.Ayse.Id, NewRequestInUnit), (scene.Bora.Id, NewRequestInUnit))); // + staff, spec 0019
    }

    [Fact]
    public async Task ARequestForwardedToTheUnit_NotifiesItsActiveStaff_NotTheOtherUnits_NorPassiveOrRoleRemoved()
    {
        // Spec 0019, AC-1 / G1: staff by role, whatever their department; a manager of the other unit who is staff here
        // is told as staff; the other unit's staff, a passive one and one whose staff role was taken away are not
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var systemStaff = await UserAdminApi.SeedNamedUserAsync(host, "Deniz Sistem", "deniz@test.local", RequestApi.ItSystem, "SystemStaff");
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Personel", "pasifp@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        var former = await UserAdminApi.SeedNamedUserAsync(host, "Eski Personel", "eski@test.local", RequestApi.ItSoftware, "SoftwareStaff");
        await RequestApi.RemoveRoleAsync(host, former, "SoftwareStaff");
        var systemManagerAndSoftwareStaff = await UserAdminApi.SeedNamedUserAsync(
            host, "Çift Rol", "cift@test.local", RequestApi.ItSystem, "ItUnitManager", "SoftwareStaff");

        var software = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazıcı arızası");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token);

        (await NotificationApi.RecipientsOfAsync(connectionString, software)).ShouldBe(Sorted(
            (scene.Manager.Id, NewRequestInUnit),
            (scene.Ayse.Id, NewRequestInUnit),
            (scene.Bora.Id, NewRequestInUnit),
            (systemManagerAndSoftwareStaff, NewRequestInUnit)));
        (await NotificationApi.RecipientsOfAsync(connectionString, system)).ShouldBe(Sorted(
            (scene.SystemManager.Id, NewRequestInUnit),
            (systemStaff, NewRequestInUnit),
            (systemManagerAndSoftwareStaff, NewRequestInUnit)));
        var staffNotification = (await NotificationApi.OfRequestAsync(connectionString, software)).Single(n => n.RecipientId == scene.Bora.Id);
        staffNotification.RequestTitle.ShouldBe("Yazıcı arızası");
        staffNotification.ActorName.ShouldBe(UnitScene.RequesterName);
        staffNotification.IsRead.ShouldBeFalse();
    }

    [Fact]
    public async Task ARequestCreatedByUnitStaff_LeavesThemOut_AndAManagerWhoIsAlsoStaffGetsOne()
    {
        // Spec 0019, AC-2
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var managerAndStaff = await UserAdminApi.SeedNamedUserAsync(
            host, "Yönetici Personel", "yp@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");

        var number = await RequestApi.CreateAsync(client, scene.Bora.Token);

        (await NotificationApi.RecipientsOfAsync(connectionString, number)).ShouldBe(Sorted(
            (scene.Manager.Id, NewRequestInUnit),
            (scene.Ayse.Id, NewRequestInUnit),
            (managerAndStaff, NewRequestInUnit)));
    }

    [Fact]
    public async Task AStaffNotification_CarriesTheEventOnly_OpensTheRequest_AndStaysAfterItLeavesTheirView()
    {
        // Spec 0019, AC-4 / G2: the staff member's notification carries the event only; it opens the request while
        // it waits in the unit; once the request is assigned to someone else, or the staff role is taken away, the
        // notification stays and the request is "Talep bulunamadı"
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        using var created = await RequestApi.PostAsync(client, scene.Requester.Token, new
        {
            itUnit = "software",
            categoryId = RequestApi.HataBildirimi,
            priority = "high",
            title = "Gizli bilgili talep",
            description = "GIZLI-ACIKLAMA-19",
        });
        created.EnsureSuccessStatusCode();
        var number = (await RequestApi.JsonOf(created)).RootElement.GetProperty("number").GetString()!;
        var second = await RequestApi.CreateAsync(client, scene.Requester.Token, "İkinci talep");
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GIZLI-YORUM-19");
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GIZLI-NOT-19", isInternal: true);

        using var page = await NotificationApi.ListAsync(client, scene.Bora.Token);
        var raw = page.RootElement.GetRawText();
        var item = page.RootElement.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("requestNumber").GetString() == number);
        item.GetProperty("kind").GetString().ShouldBe("newRequestInUnit");
        item.GetProperty("requestTitle").GetString().ShouldBe("Gizli bilgili talep");
        item.GetProperty("actorName").GetString().ShouldBe(UnitScene.RequesterName);
        item.TryGetProperty("occurredAt", out _).ShouldBeTrue();
        foreach (var secret in new[] { "GIZLI-ACIKLAMA-19", "GIZLI-YORUM-19", "GIZLI-NOT-19" })
        {
            raw.ShouldNotContain(secret);
        }

        var unreadBefore = await NotificationApi.UnreadCountAsync(client, scene.Bora.Token);
        using var read = await NotificationApi.MarkReadAsync(client, scene.Bora.Token, item.GetProperty("id").GetGuid());
        read.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NotificationApi.UnreadCountAsync(client, scene.Bora.Token)).ShouldBe(unreadBefore - 1); // review r1 I-1
        using var open = await RequestApi.GetAsync(client, scene.Bora.Token, $"{RequestApi.RequestsPath}/{number}");
        open.StatusCode.ShouldBe(HttpStatusCode.OK);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using var gone = await RequestApi.GetAsync(client, scene.Bora.Token, $"{RequestApi.RequestsPath}/{number}");
        gone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UserAdminApi.DetailOf(gone)).ShouldBe("Talep bulunamadı.");
        using var afterAssign = await NotificationApi.ListAsync(client, scene.Bora.Token);
        NotificationApi.TitlesOf(afterAssign).ShouldContain("Gizli bilgili talep");

        await RequestApi.RemoveRoleAsync(host, scene.Bora.Id, "SoftwareStaff");

        using var roleGone = await RequestApi.GetAsync(client, scene.Bora.Token, $"{RequestApi.RequestsPath}/{second}");
        roleGone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UserAdminApi.DetailOf(roleGone)).ShouldBe("Talep bulunamadı.");
        using var afterRole = await NotificationApi.ListAsync(client, scene.Bora.Token);
        NotificationApi.TitlesOf(afterRole).ShouldBe(["İkinci talep", "Gizli bilgili talep"]);
    }

    [Fact]
    public async Task AStaffNotificationThatCannotBeWritten_FailsTheCreation_AndCreatesNothing()
    {
        // Spec 0019, AC-5: the staff are among the creation's recipients; a channel that cannot write fails it
        var connectionString = await postgres.CreateDatabaseAsync();
        var fault = new ChannelFault();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            services.AddSingleton(fault);
            services.AddScoped<INotificationChannel, FailingChannel>();
        });
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        // review r1 L-1: the unit's manager is passive, so Ayşe (staff) is the only recipient — without the staff the
        // channel would not be called at all and the creation would succeed
        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Manager.Id, isActive: false);
        var before = await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request");
        fault.On = true;

        using var create = await RequestApi.PostAsync(client, scene.Bora.Token, RequestApi.ValidBody("Yazılamayacak"));

        create.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request")).ShouldBe(before);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(0);
    }

    [Fact]
    public async Task AnEarlierForwardedRequest_GetsNoStaffNotification_OnlyTheNewOne()
    {
        // Spec 0019, AC-6 / G5: a request forwarded before this spec had no staff notification (its rows are taken
        // away to stand for that state); creating a new one notifies the staff of the new one only
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var earlier = await RequestApi.CreateAsync(client, scene.Requester.Token, "Önceki talep");
        await DeleteNotificationsOfAsync(connectionString, earlier);

        var later = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yeni talep");

        (await NotificationApi.OfRequestAsync(connectionString, earlier)).ShouldBeEmpty();
        using var ayse = await NotificationApi.ListAsync(client, scene.Ayse.Token);
        NotificationApi.TitlesOf(ayse).ShouldBe(["Yeni talep"]);
    }

    [Fact]
    public async Task Assigning_NotifiesTheAssigneeAndTheRequester_NotTheManager_AndReassigningAlsoThePreviousAssignee()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazıcı arızası");
        var created = (await NotificationApi.OfRequestAsync(connectionString, number)).Count;

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        var assigned = (await NotificationApi.OfRequestAsync(connectionString, number)).Skip(created).ToList();
        assigned.Select(n => (n.RecipientId, n.Kind)).OrderBy(n => n.Kind, StringComparer.Ordinal)
            .ShouldBe(Sorted((scene.Ayse.Id, AssignedToYou), (scene.Requester.Id, YourRequestAssigned)));
        assigned.ShouldAllBe(n => n.ActorName == UnitScene.ManagerName && n.RequestTitle == "Yazıcı arızası" && n.RequestNumber == number);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();

        var reassigned = (await NotificationApi.OfRequestAsync(connectionString, number)).Skip(created + 2)
            .Select(n => (n.RecipientId, n.Kind)).OrderBy(n => n.Kind, StringComparer.Ordinal).ThenBy(n => n.RecipientId).ToArray();
        reassigned.ShouldBe(Sorted((scene.Bora.Id, AssignedToYou), (scene.Ayse.Id, ReassignedAway), (scene.Requester.Id, YourRequestAssigned)));
        (await NotificationApi.OfRequestAsync(connectionString, number)).ShouldNotContain(n => n.RecipientId == scene.Manager.Id && n.Kind != NewRequestInUnit);

        // AC-5: the previous assignee's notification leads to a request they can no longer see
        using var detail = await RequestApi.GetAsync(client, scene.Ayse.Token, $"{RequestApi.RequestsPath}/{number}");
        detail.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UserAdminApi.DetailOf(detail)).ShouldBe("Talep bulunamadı.");
    }

    [Fact]
    public async Task ReassigningAwayFromStaffWhoLeftTheUnit_DoesNotNotifyThem()
    {
        // R-4 (review r1 M-1): Ayşe lost the unit's staff role but stays active; she could not see the request just
        // before the reassignment, so she is not told about it
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.RemoveRoleAsync(host, scene.Ayse.Id, "SoftwareStaff");
        var before = (await NotificationApi.OfRequestAsync(connectionString, number)).Count;

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();

        (await NotificationApi.OfRequestAsync(connectionString, number)).Skip(before)
            .Select(n => (n.RecipientId, n.Kind)).OrderBy(n => n.Kind, StringComparer.Ordinal).ThenBy(n => n.RecipientId).ToArray()
            .ShouldBe(Sorted((scene.Bora.Id, AssignedToYou), (scene.Requester.Id, YourRequestAssigned)));
    }

    [Fact]
    public async Task AssigningTheRequestOfAPassiveRequester_NotifiesOnlyTheAssignee()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Requester.Id, isActive: false);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        (await NotificationApi.RecipientsOfAsync(connectionString, number))
            .ShouldBe(Sorted(
                (scene.Ayse.Id, AssignedToYou),
                (scene.Manager.Id, NewRequestInUnit),
                (scene.Ayse.Id, NewRequestInUnit), // + staff at creation, spec 0019 (plan A-1)
                (scene.Bora.Id, NewRequestInUnit)));
    }

    [Fact]
    public async Task AssigningStaffTheirOwnRequest_GivesThemOneNotification()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Bora.Token);

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();

        (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.RecipientId == scene.Bora.Id)
            .Select(n => n.Kind).ShouldBe([AssignedToYou]);
    }

    [Fact]
    public async Task TakingUpAndCompletingTheWork_NotifiesTheRequester_NotTheAssignee()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var before = (await NotificationApi.OfRequestAsync(connectionString, number)).Count;

        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress")).EnsureSuccessStatusCode();
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", "Toner değiştirildi.")).EnsureSuccessStatusCode();

        var steps = (await NotificationApi.OfRequestAsync(connectionString, number)).Skip(before).ToList();
        steps.Select(n => (n.RecipientId, n.Kind)).ShouldBe([(scene.Requester.Id, YourRequestInProgress), (scene.Requester.Id, YourRequestCompleted)]);
        steps.ShouldAllBe(n => n.ActorName == UnitScene.AyseName);
    }

    [Fact]
    public async Task WorkOnTheAssigneesOwnRequest_NotifiesNobody()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Bora.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();
        var before = await NotificationApi.CountAllAsync(connectionString);
        before.ShouldBeGreaterThan(0); // the creation and the assignment did notify: the path is on

        (await RequestApi.ChangeStatusFreshAsync(client, scene.Bora.Token, number, "inProgress")).EnsureSuccessStatusCode();
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Bora.Token, number, "completed", "Kendi işimi bitirdim.")).EnsureSuccessStatusCode();

        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task RefusedConcurrentChanges_WriteNoNotification()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var stale = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        (await RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, stale)).EnsureSuccessStatusCode();
        var staleForAyse = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);
        (await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", staleForAyse)).EnsureSuccessStatusCode();
        var before = await NotificationApi.CountAllAsync(connectionString);
        before.ShouldBeGreaterThan(0); // the accepted assignment and status change did notify: the path is on

        using var assign = await RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Bora.Id, stale);
        using var change = await UserAdminApi.SendAsync(
            client, HttpMethod.Post, $"{RequestApi.RequestsPath}/{number}/status", scene.Ayse.Token,
            new { status = "completed", version = staleForAyse, resolutionNote = "Toner değiştirildi." });

        assign.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        change.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(before);
    }

    [Fact]
    public async Task ANotificationThatCannotBeWritten_FailsTheAssignment_AndTheStatusChange_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var fault = new ChannelFault();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            services.AddSingleton(fault);
            services.AddScoped<INotificationChannel, FailingChannel>();
        });
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var toAssign = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanacak");
        var toProgress = await RequestApi.CreateAsync(client, scene.Requester.Token, "İşleme alınacak");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, toProgress, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var assignBefore = await RequestApi.FootprintAsync(connectionString, toAssign);
        var progressBefore = await RequestApi.FootprintAsync(connectionString, toProgress);
        fault.On = true;

        using var assign = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, toAssign, scene.Ayse.Id);
        using var change = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, toProgress, "inProgress");

        assign.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        change.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, toAssign)).ShouldBe(assignBefore);
        (await RequestApi.FootprintAsync(connectionString, toProgress)).ShouldBe(progressBefore);
    }

    [Fact]
    public async Task AnOperationRolledBackAfterItsNotificationsWereWritten_LeavesNoNotification()
    {
        // R-9 / AC-10 (review r1 M-2): the real in-app channel writes, then a later handler of the same event fails;
        // the operation rolls back and its notifications with it
        var connectionString = await postgres.CreateDatabaseAsync();
        var fault = new ChannelFault();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
        {
            services.AddSingleton(fault);
            services.AddScoped<IDomainEventSubscriber<RequestCreated>, FailingAfterNotifications>();
            services.AddScoped<IDomainEventSubscriber<RequestAssigned>, FailingAfterNotifications>();
            services.AddScoped<IDomainEventSubscriber<RequestStatusChanged>, FailingAfterNotifications>();
        });
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var toAssign = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanacak");
        var toProgress = await RequestApi.CreateAsync(client, scene.Requester.Token, "İşleme alınacak");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, toProgress, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var before = await NotificationApi.CountAllAsync(connectionString);
        before.ShouldBeGreaterThan(0); // the path writes while nothing fails
        var assignBefore = await RequestApi.FootprintAsync(connectionString, toAssign);
        var progressBefore = await RequestApi.FootprintAsync(connectionString, toProgress);
        fault.On = true;

        using var create = await RequestApi.PostAsync(client, scene.Requester.Token, RequestApi.ValidBody("Geri alınacak"));
        using var assign = await RequestApi.AssignFreshAsync(client, scene.Manager.Token, toAssign, scene.Ayse.Id);
        using var change = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, toProgress, "inProgress");

        create.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        assign.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        change.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(before);
        (await RequestApi.FootprintAsync(connectionString, toAssign)).ShouldBe(assignBefore);
        (await RequestApi.FootprintAsync(connectionString, toProgress)).ShouldBe(progressBefore);
    }

    /// <summary>Takes a request's notifications away straight in the database: the state before spec 0019 (AC-6).</summary>
    private static async Task DeleteNotificationsOfAsync(string connectionString, string number)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("DELETE FROM notifications.notifications WHERE request_number = @number", connection);
        command.Parameters.AddWithValue("number", number);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static (Guid, string)[] Sorted(params (Guid RecipientId, string Kind)[] pairs) =>
        pairs.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.RecipientId).ToArray();

    private static async Task PublishCreatedAsync(AuthTestHost host, string connectionString, string number, string status, Guid requesterId)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = host.Services.CreateAsyncScope();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);
        using (scope.ServiceProvider.GetRequiredService<ModuleTransaction>().Begin(transaction))
        {
            await scope.ServiceProvider.GetRequiredService<DomainEventPublisher>().PublishAsync(
                new RequestCreated(Guid.CreateVersion7(), number, requesterId, status, DateTimeOffset.UtcNow, "Onaylı talep", requesterId, ItUnit.Software),
                ct);
            await transaction.CommitAsync(ct);
        }
    }

    /// <summary>Switches <see cref="FailingChannel"/> and <see cref="FailingAfterNotifications"/> on.</summary>
    private sealed class ChannelFault
    {
        public bool On { get; set; }
    }

    /// <summary>
    /// Registered after the module handlers, so it runs after the notifications were written; fails once
    /// <see cref="ChannelFault.On"/> is set (review r1 M-2).
    /// </summary>
    private sealed class FailingAfterNotifications(ChannelFault fault)
        : IDomainEventSubscriber<RequestCreated>, IDomainEventSubscriber<RequestAssigned>, IDomainEventSubscriber<RequestStatusChanged>
    {
        public Task HandleAsync(RequestCreated domainEvent, CancellationToken cancellationToken) => Fail();

        public Task HandleAsync(RequestAssigned domainEvent, CancellationToken cancellationToken) => Fail();

        public Task HandleAsync(RequestStatusChanged domainEvent, CancellationToken cancellationToken) => Fail();

        private Task Fail() => fault.On ? throw new InvalidOperationException("Sonraki adım başarısız.") : Task.CompletedTask;
    }

    /// <summary>A channel that cannot write once <see cref="ChannelFault.On"/> is set (R-9).</summary>
    private sealed class FailingChannel(ChannelFault fault) : INotificationChannel
    {
        public Task DeliverAsync(IReadOnlyCollection<NotificationMessage> messages, CancellationToken cancellationToken) =>
            fault.On ? throw new InvalidOperationException("Bildirim yazılamadı.") : Task.CompletedTask;
    }
}
