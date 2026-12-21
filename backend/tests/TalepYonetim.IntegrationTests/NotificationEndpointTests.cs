using System.Net;
using System.Text.Json;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0015, AC-4, AC-5, AC-7…AC-9 (R-3…R-8): the user lists, counts and marks their own notifications and nobody
/// else's; a notification carries the event's content and nothing more of the request.
/// </summary>
[Trait("Category", "Integration")]
public sealed class NotificationEndpointTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string SecretDescription = "GIZLI-ACIKLAMA-7 sunucu parolası";
    private const string SecretComment = "GIZLI-YORUM-7";
    private const string SecretNote = "GIZLI-NOT-7";

    private static readonly string[] ItemFields = ["id", "kind", "requestNumber", "requestTitle", "actorName", "occurredAt", "isRead"];

    [Fact]
    public async Task TheList_ShowsTheUsersOwnNotifications_NewestFirst_WithTheEventsContentOnly()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await WorkedRequestAsync(client, scene);

        using var response = await RequestApi.GetAsync(client, scene.Requester.Token, NotificationApi.ListPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        using var page = JsonDocument.Parse(raw);
        var items = page.RootElement.GetProperty("items").EnumerateArray().ToArray();
        items.Select(i => i.GetProperty("kind").GetString()).ShouldBe(["yourRequestInProgress", "yourRequestAssigned"]);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(2);
        var newest = items[0];
        newest.EnumerateObject().Select(p => p.Name).ShouldBe(ItemFields, ignoreOrder: true);
        newest.GetProperty("requestNumber").GetString().ShouldBe(number);
        newest.GetProperty("requestTitle").GetString().ShouldBe("Gizli bilgili talep");
        newest.GetProperty("actorName").GetString().ShouldBe(UnitScene.AyseName);
        newest.GetProperty("isRead").GetBoolean().ShouldBeFalse();
        items[1].GetProperty("actorName").GetString().ShouldBe(UnitScene.ManagerName);

        // AC-4: nothing of the description, the comments or the internal notes, in any spelling of the JSON
        foreach (var secret in new[] { "GIZLI-ACIKLAMA-7", SecretComment, SecretNote })
        {
            raw.ShouldNotContain(secret);
            raw.ShouldNotContain(JsonEncodedText.Encode(secret).ToString());
            AllStrings(page.RootElement).ShouldNotContain(s => s.Contains(secret, StringComparison.Ordinal));
        }

        using var ayse = await NotificationApi.ListAsync(client, scene.Ayse.Token);
        ayse.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("kind").GetString())
            .ShouldBe(["assignedToYou", "newRequestInUnit"]); // staff of the unit: told of the forwarded request too (spec 0019)
        using var manager = await NotificationApi.ListAsync(client, scene.Manager.Token);
        manager.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("kind").GetString()).ShouldBe(["newRequestInUnit"]);
        using var system = await NotificationApi.ListAsync(client, scene.SystemManager.Token);
        system.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(0);

        (await NotificationApi.UnreadCountAsync(client, scene.Requester.Token)).ShouldBe(2);
        (await NotificationApi.UnreadCountAsync(client, scene.Ayse.Token)).ShouldBe(2);
        (await NotificationApi.UnreadCountAsync(client, scene.SystemManager.Token)).ShouldBe(0);
    }

    [Fact]
    public async Task MarkingAnotherUsersNotification_IsNotFound_ExactlyLikeAMissingOne_AndLeavesItUnread()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await WorkedRequestAsync(client, scene);
        var requesters = await FirstIdAsync(client, scene.Requester.Token);

        using var others = await NotificationApi.MarkReadAsync(client, scene.Ayse.Token, requesters);
        using var missing = await NotificationApi.MarkReadAsync(client, scene.Ayse.Token, Guid.CreateVersion7());
        using var notAnId = await UserAdminApi.SendAsync(client, HttpMethod.Post, NotificationApi.ListPath + "/abc/read", scene.Ayse.Token);

        others.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ProblemOf(others)).ShouldBe(await ProblemOf(missing));
        (await UserAdminApi.CodeOf(others)).ShouldBe("notification_not_found");
        notAnId.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await NotificationApi.UnreadCountAsync(client, scene.Requester.Token)).ShouldBe(2);
        using var list = await NotificationApi.ListAsync(client, scene.Requester.Token);
        list.RootElement.GetProperty("items")[0].GetProperty("isRead").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task MarkingOwnNotificationRead_LowersTheCount_AndMarkingItAgainChangesNothing()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await WorkedRequestAsync(client, scene);
        var id = await FirstIdAsync(client, scene.Requester.Token);

        using var first = await NotificationApi.MarkReadAsync(client, scene.Requester.Token, id);
        using var again = await NotificationApi.MarkReadAsync(client, scene.Requester.Token, id);

        first.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        again.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NotificationApi.UnreadCountAsync(client, scene.Requester.Token)).ShouldBe(1);
        using var list = await NotificationApi.ListAsync(client, scene.Requester.Token);
        list.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("isRead").GetBoolean()).ShouldBe([true, false]);
    }

    [Fact]
    public async Task MarkingAllRead_ClearsTheUsersOwnCount_AndNoOneElses()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        await WorkedRequestAsync(client, scene);

        using var all = await NotificationApi.ReadAllAsync(client, scene.Requester.Token);
        using var nothingLeft = await NotificationApi.ReadAllAsync(client, scene.Requester.Token);

        all.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        nothingLeft.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await NotificationApi.UnreadCountAsync(client, scene.Requester.Token)).ShouldBe(0);
        (await NotificationApi.UnreadCountAsync(client, scene.Ayse.Token)).ShouldBe(2); // assigned + forwarded (spec 0019)
        (await NotificationApi.UnreadCountAsync(client, scene.Manager.Token)).ShouldBe(1);
    }

    [Fact]
    public async Task WithoutASession_EveryNotificationEndpointIsUnauthorized()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();

        using var list = await UserAdminApi.SendAsync(client, HttpMethod.Get, NotificationApi.ListPath, null);
        using var count = await UserAdminApi.SendAsync(client, HttpMethod.Get, NotificationApi.UnreadCountPath, null);
        using var read = await NotificationApi.MarkReadAsync(client, null, Guid.CreateVersion7());
        using var all = await NotificationApi.ReadAllAsync(client, null);

        new[] { list, count, read, all }.Select(r => r.StatusCode).ShouldAllBe(s => s == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TwentyOneNotifications_AreTwentyNewestOnThePage_AndOneOnTheNext_TenInThePanel()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "okur@test.local");
        await NotificationApi.SeedAsync(connectionString, userId, 21);

        using var first = await NotificationApi.ListAsync(client, token);
        using var second = await NotificationApi.ListAsync(client, token, "?page=2");
        using var panel = await NotificationApi.ListAsync(client, token, "?pageSize=10");

        NotificationApi.TitlesOf(first).ShouldBe(Enumerable.Range(2, 20).Reverse().Select(i => $"Bildirim {i}").ToArray());
        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(21);
        first.RootElement.GetProperty("pageSize").GetInt32().ShouldBe(20);
        NotificationApi.TitlesOf(second).ShouldBe(["Bildirim 1"]);
        second.RootElement.GetProperty("page").GetInt32().ShouldBe(2);
        NotificationApi.TitlesOf(panel).ShouldBe(Enumerable.Range(12, 10).Reverse().Select(i => $"Bildirim {i}").ToArray());
    }

    [Fact]
    public async Task ExactlyTwentyNotifications_LeaveTheNextPageEmpty()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "okur@test.local");
        await NotificationApi.SeedAsync(connectionString, userId, 20);

        using var first = await NotificationApi.ListAsync(client, token);
        using var second = await NotificationApi.ListAsync(client, token, "?page=2");

        NotificationApi.TitlesOf(first).Length.ShouldBe(20);
        first.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(20);
        NotificationApi.TitlesOf(second).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("?page=0", "page")]
    [InlineData("?pageSize=0", "pageSize")]
    [InlineData("?pageSize=21", "pageSize")]
    public async Task AnInvalidPageOrPageSize_IsRefusedWithAFieldError(string query, string field)
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, token) = await RequestApi.SignedInUserAsync(host, client, "okur@test.local");

        using var response = await RequestApi.GetAsync(client, token, NotificationApi.ListPath + query);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var body = await RequestApi.JsonOf(response);
        body.RootElement.GetProperty("errors").TryGetProperty(field, out _).ShouldBeTrue();
    }

    /// <summary>
    /// A request with a secret description, a comment and an internal note, assigned to Ayşe and taken up by her: the
    /// requester has two notifications, Ayşe one, the manager one.
    /// </summary>
    private static async Task<string> WorkedRequestAsync(HttpClient client, UnitScene scene)
    {
        using var created = await RequestApi.PostAsync(client, scene.Requester.Token, new
        {
            itUnit = "software",
            categoryId = RequestApi.HataBildirimi,
            priority = "high",
            title = "Gizli bilgili talep",
            description = SecretDescription,
        });
        created.EnsureSuccessStatusCode();
        var number = (await RequestApi.JsonOf(created)).RootElement.GetProperty("number").GetString()!;
        await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, SecretComment);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, SecretNote, isInternal: true);
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress")).EnsureSuccessStatusCode();
        return number;
    }

    private static async Task<Guid> FirstIdAsync(HttpClient client, string token)
    {
        using var list = await NotificationApi.ListAsync(client, token);
        return list.RootElement.GetProperty("items")[0].GetProperty("id").GetGuid();
    }

    private static async Task<string> ProblemOf(HttpResponseMessage response)
    {
        using var body = await RequestApi.JsonOf(response);
        var root = body.RootElement;
        return string.Join('|', root.GetProperty("status").GetInt32(), root.GetProperty("title").GetString(), root.GetProperty("detail").GetString(), root.GetProperty("code").GetString());
    }

    private static IEnumerable<string> AllStrings(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => AllStrings(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(AllStrings),
        _ => [],
    };
}
