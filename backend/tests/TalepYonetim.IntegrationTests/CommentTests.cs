using System.Net;
using System.Text.Json;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0012, AC-1…AC-6 and AC-8 (R-1…R-6, R-8): comments and internal notes, and every refusal.</summary>
[Trait("Category", "Integration")]
public sealed class CommentTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task TheRequester_TheManager_AndTheAssignee_WriteAndReadEachOthersComments_InOrder()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        using (var fresh = await RequestApi.DetailAsync(client, scene.Requester.Token, number))
        {
            fresh.RootElement.GetProperty("comments").GetArrayLength().ShouldBe(0); // "Henüz yorum yok"
            fresh.RootElement.GetProperty("canComment").GetBoolean().ShouldBeTrue();
        }

        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        using (var first = await RequestApi.CommentAsync(client, scene.Requester.Token, number, "  Yazıcı hâlâ çalışmıyor.  "))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(first);
            var comment = Last(body, "comments");
            comment.GetProperty("authorName").GetString().ShouldBe(UnitScene.RequesterName);
            comment.GetProperty("body").GetString().ShouldBe("Yazıcı hâlâ çalışmıyor.");
            comment.GetProperty("kind").GetString().ShouldBe("comment");
            var line = Last(body, "history");
            line.GetProperty("kind").GetString().ShouldBe("commentAdded");
            line.GetProperty("actorName").GetString().ShouldBe(UnitScene.RequesterName);
            line.GetProperty("status").GetString().ShouldBe("assigned");
            line.ToString().ShouldNotContain("Yazıcı hâlâ"); // the text is not repeated in the history (R-8)
        }

        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "Personel yarın uğrayacak.");
        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, "Toner sipariş edildi.");

        foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token, scene.Ayse.Token })
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            Bodies(detail).ShouldBe(["Yazıcı hâlâ çalışmıyor.", "Personel yarın uğrayacak.", "Toner sipariş edildi."]);
            Authors(detail).ShouldBe([UnitScene.RequesterName, UnitScene.ManagerName, UnitScene.AyseName]);
            Kinds(detail, "history").Count(k => k == "commentAdded").ShouldBe(3);
        }
    }

    [Fact]
    public async Task TheAdmin_CommentsOnTheirOwnRequest_AndAnAuthorDeactivatedLater_KeepsTheirName()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var own = await RequestApi.CreateAsync(client, admin, "Yöneticinin talebi");
        await RequestApi.CommentOkAsync(client, admin, own, "Kendi talebime not.");
        await RequestApi.CommentOkAsync(client, admin, own, "Dahili not da yazabilirim.", isInternal: true); // an IT role (G6)

        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, "Bakıyorum.");
        await UserAdminApi.SetActiveDirectlyAsync(host, scene.Ayse.Id, isActive: false);

        using var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number);
        Authors(detail).ShouldBe([UnitScene.AyseName]); // G7
    }

    [Fact]
    public async Task TextRules_RefuseEmptyBlankAndTooLong_AcceptTwoThousand_AndKeepTheTextAsWritten()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        foreach (var (body, message) in new[]
        {
            ((string?)null, "Yorum boş olamaz."),
            ("", "Yorum boş olamaz."),
            ("   \n  ", "Yorum boş olamaz."),
            (new string('a', 2001), "Yorum en fazla 2000 karakter olabilir."),
            ("a\u0000b", "Bu alanda kullanılamayan bir karakter var."),
        })
        {
            using var refused = await RequestApi.CommentAsync(client, scene.Requester.Token, number, body);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(refused, "body")).ShouldBe(message);
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);

        await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, new string('ş', 2000));
        await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, "<b>kalın</b>\nikinci satır");
        using var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number);
        Bodies(detail).ShouldBe([new string('ş', 2000), "<b>kalın</b>\nikinci satır"]);
    }

    [Fact]
    public async Task ItRolesWhoSeeTheRequest_WriteInternalNotes_WithTheirOwnLine()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        foreach (var token in new[] { scene.Manager.Token, scene.Ayse.Token })
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeTrue();
        }

        using (var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number))
        {
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeFalse();
        }

        using (var note = await RequestApi.CommentAsync(client, scene.Manager.Token, number, "Dış servis yanıtı bekleniyor.", isInternal: true))
        {
            note.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(note);
            Last(body, "comments").GetProperty("kind").GetString().ShouldBe("internalNote");
            Last(body, "history").GetProperty("kind").GetString().ShouldBe("internalNoteAdded");
            Last(body, "history").GetProperty("actorName").GetString().ShouldBe(UnitScene.ManagerName);
        }

        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, "Parça geldi.", isInternal: true);
        using var seen = await RequestApi.DetailAsync(client, scene.Ayse.Token, number);
        Kinds(seen, "comments").ShouldBe(["internalNote", "internalNote"]);
    }

    [Fact]
    public async Task InternalNotes_NeverReachAUserWithoutAnItRole_InAnyAnswer()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GİZLİ-NOT-1", isInternal: true);
        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, "Herkese açık yanıt.");

        // the detail, and the answer to the requester's own comment: no note, no line, no trace of either
        string detailText;
        using (var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number))
        {
            detailText = detail.RootElement.GetRawText();
            Bodies(detail).ShouldBe(["Herkese açık yanıt."]);
            Kinds(detail, "history").ShouldNotContain("internalNoteAdded");
        }

        detailText.ShouldNotContain("GİZLİ-NOT-1");
        detailText.ShouldNotContain("\"internalNote"); // a kind, or a history line's "internalNoteAdded" (not "canWriteInternalNote")
        using (var own = await RequestApi.CommentAsync(client, scene.Requester.Token, number, "Teşekkürler."))
        {
            var text = await own.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            own.StatusCode.ShouldBe(HttpStatusCode.OK);
            text.ShouldNotContain("GİZLİ-NOT-1");
            text.ShouldNotContain("\"internalNote");
        }

        // asking for one: 403, nothing written
        var before = await RequestApi.FootprintAsync(connectionString, number);
        using (var refused = await RequestApi.CommentAsync(client, scene.Requester.Token, number, "Benim notum", isInternal: true))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await UserAdminApi.CodeOf(refused)).ShouldBe("internal_note_not_allowed");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task ARequesterWithAnItRole_ReadsTheInternalNotesOfTheirOwnRequest_UntilTheRoleIsTakenAway()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var deniz = await RequestApi.SignedInNamedAsync(host, client, "Deniz Sistem", "deniz@test.local", RequestApi.ItSystem, "Requester", "SystemStaff");
        var number = await RequestApi.CreateAsync(client, deniz.Token, "Deniz'in talebi"); // BT Yazılım: Deniz is not its staff
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "GİZLİ-NOT-2", isInternal: true);

        using (var detail = await RequestApi.DetailAsync(client, deniz.Token, number))
        {
            Bodies(detail).ShouldBe(["GİZLİ-NOT-2"]); // by role (Q3)
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeTrue();
        }

        // the role is read from the database on the next request, not from the token (plan 0012, Risk 1)
        await RequestApi.RemoveRoleAsync(host, deniz.UserId, "SystemStaff");
        using (var detail = await RequestApi.DetailAsync(client, deniz.Token, number))
        {
            Bodies(detail).ShouldBeEmpty();
            Kinds(detail, "history").ShouldNotContain("internalNoteAdded");
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeFalse();
        }

        using var refused = await RequestApi.CommentAsync(client, deniz.Token, number, "Not", isInternal: true);
        refused.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Staff_CommentAndInternalNoteOnForwarded()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        // the unit's staff see the forwarded, unassigned request: they comment and write internal notes (spec 0018, R-5)
        await RequestApi.CommentOkAsync(client, scene.Ayse.Token, number, "Hangi kattaki yazıcı?");
        await RequestApi.CommentOkAsync(client, scene.Bora.Token, number, "Benzer bir arıza geçen ay da oldu.", isInternal: true);

        using var seenByStaff = await RequestApi.DetailAsync(client, scene.Ayse.Token, number);
        Kinds(seenByStaff, "comments").ShouldBe(["comment", "internalNote"]);
        Authors(seenByStaff).ShouldBe([UnitScene.AyseName, UnitScene.BoraName]);

        // the requester reads the comment, never the internal note (spec 0012)
        using var seenByRequester = await RequestApi.DetailAsync(client, scene.Requester.Token, number);
        Bodies(seenByRequester).ShouldBe(["Hangi kattaki yazıcı?"]);
        Kinds(seenByRequester, "history").ShouldNotContain("internalNoteAdded");
    }

    [Fact]
    public async Task UsersWhoDoNotSeeTheRequest_GetNotFound_AndNothingIsWritten()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, admin) = await UserAdminApi.SignedInAdminAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Bora.Id)).EnsureSuccessStatusCode();
        var neverHers = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, neverHers, scene.Bora.Id)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var neverHersBefore = await RequestApi.FootprintAsync(connectionString, neverHers);

        // another staff member of the same unit who was never assigned to it (VERIFY V-1)
        foreach (var isInternal in new[] { false, true })
        {
            using var hidden = await RequestApi.CommentAsync(client, scene.Ayse.Token, neverHers, "Yorum", isInternal);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
        }

        // the former assignee, the other unit's manager, the admin
        foreach (var token in new[] { scene.Ayse.Token, scene.SystemManager.Token, admin })
        {
            foreach (var isInternal in new[] { false, true })
            {
                using var hidden = await RequestApi.CommentAsync(client, token, number, "Yorum", isInternal);
                hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
                (await UserAdminApi.CodeOf(hidden)).ShouldBe("request_not_found");
            }
        }

        using var missing = await RequestApi.CommentAsync(client, scene.Requester.Token, "TLP-2026-999999", "Yorum");
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.FootprintAsync(connectionString, neverHers)).ShouldBe(neverHersBefore);
    }

    [Fact]
    public async Task OpenStatuses_TakeComments_ClosedOnesRefuseThem_AndStillShowTheEarlierOnes()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        foreach (var status in new[] { "ForwardedToUnit", "Assigned", "InProgress", "Completed" })
        {
            await RequestApi.SetStatusAsync(connectionString, number, status);
            await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, $"{status} yorumu");
            await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, $"{status} notu", isInternal: true);
        }

        foreach (var status in new[] { "Closed", "Rejected", "Cancelled" })
        {
            await RequestApi.SetStatusAsync(connectionString, number, status);
            var before = await RequestApi.FootprintAsync(connectionString, number);
            foreach (var (token, isInternal) in new[] { (scene.Requester.Token, false), (scene.Manager.Token, true) })
            {
                using var refused = await RequestApi.CommentAsync(client, token, number, "Geç kalan yorum", isInternal);
                refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
                (await UserAdminApi.CodeOf(refused)).ShouldBe("comments_closed");
                (await UserAdminApi.DetailOf(refused)).ShouldBe("Bu talebe yorum yazılamaz.");
            }

            (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
            using var detail = await RequestApi.DetailAsync(client, scene.Requester.Token, number);
            detail.RootElement.GetProperty("canComment").GetBoolean().ShouldBeFalse();
            detail.RootElement.GetProperty("canWriteInternalNote").GetBoolean().ShouldBeFalse();
            Bodies(detail).Length.ShouldBe(4); // the earlier comments, the notes left out
        }
    }

    [Fact]
    public async Task AComment_LeavesTheVersion_SoAnAssignmentOrAStatusChangeReadBeforeIt_StillGoesThrough()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);

        var managersVersion = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, "Acil lütfen.");
        await RequestApi.CommentOkAsync(client, scene.Manager.Token, number, "Not.", isInternal: true);
        (await RequestApi.VersionOfAsync(client, scene.Requester.Token, number)).ShouldBe(managersVersion);
        using (var assigned = await RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, managersVersion))
        {
            assigned.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var aysesVersion = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);
        await RequestApi.CommentOkAsync(client, scene.Requester.Token, number, "Hâlâ bekliyorum.");
        using var started = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", aysesVersion);
        started.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ACommentWhoseHistoryLineCannotBeWritten_IsNotWrittenEither()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        // Deferred to the commit, so it fails after both inserts whatever order EF sends them in.
        await RequestApi.ScalarAsync<object>(connectionString, """
            CREATE FUNCTION requests.refuse_comment_line() RETURNS trigger AS $$
            BEGIN RAISE EXCEPTION 'test failure on the history line'; END $$ LANGUAGE plpgsql;
            CREATE CONSTRAINT TRIGGER refuse_comment_line AFTER INSERT ON requests.request_history
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW WHEN (NEW.kind = 'CommentAdded') EXECUTE FUNCTION requests.refuse_comment_line();
            SELECT 1;
            """);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.CommentAsync(client, scene.Requester.Token, number, "Yazılamayacak yorum");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before); // R-8, AC-8
    }

    private static JsonElement Last(JsonDocument detail, string list)
    {
        var items = detail.RootElement.GetProperty(list);
        return items[items.GetArrayLength() - 1];
    }

    private static string[] Bodies(JsonDocument detail) =>
        detail.RootElement.GetProperty("comments").EnumerateArray().Select(c => c.GetProperty("body").GetString()!).ToArray();

    private static string[] Authors(JsonDocument detail) =>
        detail.RootElement.GetProperty("comments").EnumerateArray().Select(c => c.GetProperty("authorName").GetString()!).ToArray();

    private static string[] Kinds(JsonDocument detail, string list) =>
        detail.RootElement.GetProperty(list).EnumerateArray().Select(c => c.GetProperty("kind").GetString()!).ToArray();

    private static async Task<string?> ErrorOf(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").TryGetProperty(field, out var messages) ? messages[0].GetString() : null;
    }
}
