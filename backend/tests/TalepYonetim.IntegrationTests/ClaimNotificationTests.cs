using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Notifications.Contracts;
using TalepYonetim.Notifications.Domain;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0021, AC-1…AC-5 (R-1…R-7): when the unit's staff claim a request, the unit's active managers are told — who
/// is, who is not, that a manager's own assignments tell no manager, what the notice carries, and that it lives and
/// dies with the claim.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ClaimNotificationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string UnitRequestClaimed = "UnitRequestClaimed";
    private const string NewRequestInUnit = "NewRequestInUnit";

    [Fact]
    public async Task AClaim_NotifiesTheUnitsActiveManagers_OnlyThem()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var second = await UserAdminApi.SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");
        var passive = await UserAdminApi.SeedNamedUserAsync(host, "Pasif Yönetici", "pasif@test.local", RequestApi.ItSoftware, "ItUnitManager");
        await UserAdminApi.SetActiveDirectlyAsync(host, passive, isActive: false);
        // manages BT Sistem and is staff of BT Yazılım: a manager of the system unit only (G2)
        var cross = await UserAdminApi.SeedNamedUserAsync(
            host, "Sistem Yöneticisi Yazılımcı", "capraz@test.local", RequestApi.ItSystem, "ItUnitManager", "SoftwareStaff");
        var (_, systemStaff) = await RequestApi.SignedInNamedAsync(
            host, client, "Deniz Sistem", "deniz@test.local", RequestApi.ItSystem, "SystemStaff");
        var software = await RequestApi.CreateAsync(client, scene.Requester.Token, "Yazılım talebi");
        var system = await RequestApi.CreateSystemAsync(client, scene.Requester.Token, "Sistem talebi");

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, software)).EnsureSuccessStatusCode();
        (await RequestApi.ClaimFreshAsync(client, systemStaff, system)).EnsureSuccessStatusCode();

        (await RecipientsOf(connectionString, software, UnitRequestClaimed)).ShouldBe(Sorted(scene.Manager.Id, second));
        (await RecipientsOf(connectionString, system, UnitRequestClaimed)).ShouldBe(Sorted(scene.SystemManager.Id, cross));
        var notices = (await NotificationApi.OfRequestAsync(connectionString, software)).Where(n => n.Kind == UnitRequestClaimed).ToList();
        notices.ShouldAllBe(n => n.ActorName == UnitScene.BoraName && n.RequestTitle == "Yazılım talebi" && !n.IsRead);

        // the requester is told as before; the claimer is told of nothing (R-4)
        var ofTheClaim = (await NotificationApi.OfRequestAsync(connectionString, software)).Where(n => n.Kind != NewRequestInUnit).ToList();
        ofTheClaim.Where(n => n.Kind != UnitRequestClaimed).Select(n => (n.RecipientId, n.Kind))
            .ShouldBe([(scene.Requester.Id, "YourRequestAssigned")]);
        ofTheClaim.ShouldNotContain(n => n.RecipientId == scene.Bora.Id);
    }

    [Fact]
    public async Task AManagerWhoIsStaffClaims_TheOtherManagersAreTold_NotThemselves()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (selfId, selfToken) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        (await RequestApi.ClaimFreshAsync(client, selfToken, number)).EnsureSuccessStatusCode();

        (await RecipientsOf(connectionString, number, UnitRequestClaimed)).ShouldBe([scene.Manager.Id]);
        (await NotificationApi.OfRequestAsync(connectionString, number))
            .Where(n => n.RecipientId == selfId).Select(n => n.Kind).ShouldBe([NewRequestInUnit]); // from the creation only
    }

    [Fact]
    public async Task ARequesterWhoManagesTheUnit_GetsOneNotification()
    {
        // S3: the manager who opened the request is told "Talebiniz atandı" only; the unit's other manager is told of the claim
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var second = await UserAdminApi.SeedNamedUserAsync(host, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");
        var number = await RequestApi.CreateAsync(client, scene.Manager.Token, "Yöneticinin talebi");

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        (await NotificationApi.OfRequestAsync(connectionString, number))
            .Where(n => n.RecipientId == scene.Manager.Id).Select(n => n.Kind).ShouldBe(["YourRequestAssigned"]);
        (await RecipientsOf(connectionString, number, UnitRequestClaimed)).ShouldBe([second]);
    }

    [Fact]
    public async Task AssignmentsAndReassignments_ByAManager_TellNoManagerOfAClaim()
    {
        // R-3 / G3: a manager's assignment, a reassignment, and a manager who is staff assigning the request to themselves
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (selfId, selfToken) = await RequestApi.SignedInNamedAsync(
            host, client, "Çalışan Yönetici", "calisan@test.local", RequestApi.ItSoftware, "ItUnitManager", "SoftwareStaff");
        var assigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanan");
        var toSelf = await RequestApi.CreateAsync(client, scene.Requester.Token, "Kendine atanan");

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, assigned, scene.Bora.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, assigned, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, selfToken, toSelf, selfId)).EnsureSuccessStatusCode();

        (await RecipientsOf(connectionString, assigned, UnitRequestClaimed)).ShouldBeEmpty();
        (await RecipientsOf(connectionString, toSelf, UnitRequestClaimed)).ShouldBeEmpty();
        // the recipients of those operations are as they were (spec 0015)
        (await NotificationApi.RecipientsOfAsync(connectionString, assigned)).Where(r => r.Kind != NewRequestInUnit)
            .ShouldBe(SortedPairs(
                (scene.Bora.Id, "AssignedToYou"),
                (scene.Ayse.Id, "AssignedToYou"),
                (scene.Requester.Id, "YourRequestAssigned"),
                (scene.Requester.Id, "YourRequestAssigned"),
                (scene.Bora.Id, "ReassignedAway")));
        (await NotificationApi.RecipientsOfAsync(connectionString, toSelf)).Where(r => r.Kind != NewRequestInUnit)
            .ShouldBe([(scene.Requester.Id, "YourRequestAssigned")]);
    }

    [Fact]
    public async Task AManagersNotice_CarriesTheEventOnly_OpensTheRequest_AndStaysAfterTheRoleGoes()
    {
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
            description = "GIZLI-ACIKLAMA-21",
        });
        created.EnsureSuccessStatusCode();
        var number = (await RequestApi.JsonOf(created)).RootElement.GetProperty("number").GetString()!;
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GIZLI-YORUM-21");
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GIZLI-NOT-21", isInternal: true);

        (await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number)).EnsureSuccessStatusCode();

        using var page = await NotificationApi.ListAsync(client, scene.Manager.Token);
        var raw = page.RootElement.GetRawText();
        var item = page.RootElement.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("requestNumber").GetString() == number && i.GetProperty("kind").GetString() == "unitRequestClaimed");
        item.GetProperty("requestTitle").GetString().ShouldBe("Gizli bilgili talep");
        item.GetProperty("actorName").GetString().ShouldBe(UnitScene.BoraName);
        item.TryGetProperty("occurredAt", out _).ShouldBeTrue();
        item.GetProperty("isRead").GetBoolean().ShouldBeFalse();
        foreach (var secret in new[] { "GIZLI-ACIKLAMA-21", "GIZLI-YORUM-21", "GIZLI-NOT-21" })
        {
            raw.ShouldNotContain(secret);
        }

        var unreadBefore = await NotificationApi.UnreadCountAsync(client, scene.Manager.Token);
        using var read = await NotificationApi.MarkReadAsync(client, scene.Manager.Token, item.GetProperty("id").GetGuid());
        read.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NotificationApi.UnreadCountAsync(client, scene.Manager.Token)).ShouldBe(unreadBefore - 1);
        using var open = await RequestApi.GetAsync(client, scene.Manager.Token, $"{RequestApi.RequestsPath}/{number}");
        open.StatusCode.ShouldBe(HttpStatusCode.OK);

        await RequestApi.RemoveRoleAsync(host, scene.Manager.Id, "ItUnitManager");

        using var gone = await RequestApi.GetAsync(client, scene.Manager.Token, $"{RequestApi.RequestsPath}/{number}");
        gone.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await UserAdminApi.DetailOf(gone)).ShouldBe("Talep bulunamadı.");
        using var after = await NotificationApi.ListAsync(client, scene.Manager.Token);
        after.RootElement.GetProperty("items").EnumerateArray()
            .Count(i => i.GetProperty("requestNumber").GetString() == number && i.GetProperty("kind").GetString() == "unitRequestClaimed")
            .ShouldBe(1);
    }

    [Fact]
    public async Task ARefusedOrLostClaim_TellsNoManager()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        // a claim from a screen read before a change (409)
        var stale = await RequestApi.CreateAsync(client, scene.Requester.Token, "Eski ekran");
        var staleVersion = await RequestApi.VersionOfAsync(client, scene.Bora.Token, stale);
        await RequestApi.ScalarAsync<int>(
            connectionString, $"WITH changed AS (UPDATE requests.request SET title = title WHERE number = '{stale}' RETURNING 1) SELECT count(*)::int FROM changed");
        using (var refused = await RequestApi.ClaimAsync(client, scene.Bora.Token, stale, staleVersion))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        // a claim of a request the manager already assigned
        var taken = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmış");
        var takenVersion = await RequestApi.VersionOfAsync(client, scene.Bora.Token, taken);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, taken, scene.Ayse.Id)).EnsureSuccessStatusCode();
        using (var refused = await RequestApi.ClaimAsync(client, scene.Bora.Token, taken, takenVersion))
        {
            refused.IsSuccessStatusCode.ShouldBeFalse();
        }

        (await RecipientsOf(connectionString, stale, UnitRequestClaimed)).ShouldBeEmpty();
        (await RecipientsOf(connectionString, taken, UnitRequestClaimed)).ShouldBeEmpty();

        // two claims at once: the manager is told once, of the winner
        for (var round = 0; round < 3; round++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yarış {round}");
            var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);

            var responses = await Task.WhenAll(
                RequestApi.ClaimAsync(client, scene.Ayse.Token, number, version),
                RequestApi.ClaimAsync(client, scene.Bora.Token, number, version));

            responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
            var winner = responses[0].StatusCode == HttpStatusCode.OK ? UnitScene.AyseName : UnitScene.BoraName;
            var notices = (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.Kind == UnitRequestClaimed).ToList();
            notices.ShouldHaveSingleItem().RecipientId.ShouldBe(scene.Manager.Id);
            notices[0].ActorName.ShouldBe(winner);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task AManagersNoticeThatCannotBeWritten_FailsTheClaim_AndChangesNothing()
    {
        // R-6: Bora claims his own request, so the managers' notice is all the claim writes; it cannot be written
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<INotificationChannel, NoClaimNoticeChannel>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Bora.Token, "Kendi talebim");
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var notificationsBefore = await NotificationApi.CountAllAsync(connectionString);

        using var response = await RequestApi.ClaimFreshAsync(client, scene.Bora.Token, number);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestAssigned'")).ShouldBe(0);
        (await NotificationApi.CountAllAsync(connectionString)).ShouldBe(notificationsBefore);
    }

    private static async Task<Guid[]> RecipientsOf(string connectionString, string number, string kind) =>
        (await NotificationApi.OfRequestAsync(connectionString, number)).Where(n => n.Kind == kind).Select(n => n.RecipientId).Order().ToArray();

    private static Guid[] Sorted(params Guid[] ids) => ids.Order().ToArray();

    private static (Guid, string)[] SortedPairs(params (Guid RecipientId, string Kind)[] pairs) =>
        pairs.OrderBy(p => p.Kind, StringComparer.Ordinal).ThenBy(p => p.RecipientId).ToArray();

    /// <summary>A channel that cannot write a claim notice to the unit's managers; it writes nothing else either.</summary>
    private sealed class NoClaimNoticeChannel : INotificationChannel
    {
        public Task DeliverAsync(IReadOnlyCollection<NotificationMessage> messages, CancellationToken cancellationToken) =>
            messages.Any(m => m.Kind == NotificationKind.UnitRequestClaimed)
                ? throw new InvalidOperationException("Bildirim yazılamadı.")
                : Task.CompletedTask;
    }
}
