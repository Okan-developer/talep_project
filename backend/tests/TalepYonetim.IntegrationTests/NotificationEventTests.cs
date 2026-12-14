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
/// that a notification lives and dies with the operation that caused it.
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
            .ShouldBe(Sorted((scene.Manager.Id, NewRequestInUnit), (second, NewRequestInUnit)));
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

        (await NotificationApi.RecipientsOfAsync(connectionString, number)).ShouldBe(Sorted((second, NewRequestInUnit)));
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
        (await NotificationApi.RecipientsOfAsync(connectionString, "TLP-2026-900002")).ShouldBe(Sorted((scene.Manager.Id, NewRequestInUnit)));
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
            .ShouldBe(Sorted((scene.Ayse.Id, AssignedToYou), (scene.Manager.Id, NewRequestInUnit)));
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
