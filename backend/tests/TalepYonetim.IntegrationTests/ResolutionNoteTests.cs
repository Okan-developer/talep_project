using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using TalepYonetim.Requests.Contracts;
using TalepYonetim.SharedKernel;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0012, AC-7 and AC-8 (R-7 / R-8): the resolution note written with the completion.</summary>
[Trait("Category", "Integration")]
public sealed class ResolutionNoteTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Completing_WithANote_WritesItAsAResolutionNote_EveryoneReads_AfterTheCompletedLine()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await InProgressAsync(client, scene);

        using (var completed = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", "  Toner değiştirildi.\nTest sayfası basıldı.  "))
        {
            completed.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var body = await RequestApi.JsonOf(completed);
            body.RootElement.GetProperty("status").GetString().ShouldBe("completed");
            var kinds = body.RootElement.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("kind").GetString()).ToArray();
            kinds[^2..].ShouldBe(["completed", "commentAdded"]);
        }

        foreach (var token in new[] { scene.Requester.Token, scene.Manager.Token })
        {
            using var detail = await RequestApi.DetailAsync(client, token, number);
            var note = detail.RootElement.GetProperty("comments").EnumerateArray().ShouldHaveSingleItem();
            note.GetProperty("kind").GetString().ShouldBe("resolutionNote");
            note.GetProperty("body").GetString().ShouldBe("Toner değiştirildi.\nTest sayfası basıldı.");
            note.GetProperty("authorName").GetString().ShouldBe(UnitScene.AyseName);
            var kinds = detail.RootElement.GetProperty("history").EnumerateArray().Select(h => h.GetProperty("kind").GetString()).ToArray();
            kinds[^2..].ShouldBe(["completed", "commentAdded"]); // read back from the database, not the tracked objects
        }

        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestStatusChanged' AND details LIKE '%→ completed'")).ShouldBe(1);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \n ")]
    public async Task Completing_WithABlankNote_CompletesTheRequest_WithoutAComment(string? note)
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await InProgressAsync(client, scene);

        using var completed = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", note);

        completed.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var body = await RequestApi.JsonOf(completed);
        body.RootElement.GetProperty("status").GetString().ShouldBe("completed");
        body.RootElement.GetProperty("comments").GetArrayLength().ShouldBe(0);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request_comment")).ShouldBe(0);
    }

    [Fact]
    public async Task ANoteTooLong_OrSentWithIsleme_al_IsAFieldError_AndNothingIsWritten()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();

        var before = await RequestApi.FootprintAsync(connectionString, number);
        using (var early = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress", "Henüz bitmedi"))
        {
            early.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(early, "resolutionNote")).ShouldBe("Çözüm notu yalnızca tamamlarken yazılır.");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);

        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress")).EnsureSuccessStatusCode();
        before = await RequestApi.FootprintAsync(connectionString, number);
        foreach (var (note, message) in new[]
        {
            (new string('a', 2001), "Çözüm notu en fazla 2000 karakter olabilir."),
            ("a\u0000b", "Bu alanda kullanılamayan bir karakter var."),
        })
        {
            using var refused = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", note);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(refused, "resolutionNote")).ShouldBe(message);
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before); // still İşlemde, no comment, no line, no audit

        using var accepted = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", new string('ş', 2000));
        accepted.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TheCompletionRulesOfSpec0011_StillHold_AndARefusedCompletionWritesNoNote()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var assigned = await RequestApi.CreateAsync(client, scene.Requester.Token, "Atanmış");
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, assigned, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var number = await InProgressAsync(client, scene);
        var before = await RequestApi.FootprintAsync(connectionString, number);
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);

        // sees it, is not the assignee: 403; does not see it: 404
        foreach (var (token, expected) in new[]
        {
            (scene.Requester.Token, HttpStatusCode.Forbidden),
            (scene.Manager.Token, HttpStatusCode.Forbidden),
            (scene.Bora.Token, HttpStatusCode.NotFound),
        })
        {
            using var refused = await SendAsync(client, token, number, "completed", version, "Not");
            refused.StatusCode.ShouldBe(expected);
        }

        // an old version: "Talep bu arada değişti."
        using (var stale = await SendAsync(client, scene.Ayse.Token, number, "completed", version - 1, "Not"))
        {
            stale.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await UserAdminApi.CodeOf(stale)).ShouldBe("request_changed");
        }

        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);

        // not İşlemde: the transition is refused, the note with it
        var assignedBefore = await RequestApi.FootprintAsync(connectionString, assigned);
        using (var early = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, assigned, "completed", "Not"))
        {
            early.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ErrorOf(early, "status")).ShouldBe("Talep bu durumda bu işlem yapılamaz.");
        }

        (await RequestApi.FootprintAsync(connectionString, assigned)).ShouldBe(assignedBefore);
    }

    [Fact]
    public async Task AFailureAfterTheAuditEntry_RollsBackTheNote_TheStatus_TheHistory_AndTheAuditEntry()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString, testServices: services =>
            services.AddScoped<IDomainEventSubscriber<RequestStatusChanged>, FailingOnCompletion>());
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await InProgressAsync(client, scene);
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "completed", "Toner değiştirildi.");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
        (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM requests.request_comment")).ShouldBe(0);
    }

    /// <summary>A request of the BT Yazılım requester, assigned to Ayşe and taken into work.</summary>
    private static async Task<string> InProgressAsync(HttpClient client, UnitScene scene)
    {
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        (await RequestApi.ChangeStatusFreshAsync(client, scene.Ayse.Token, number, "inProgress")).EnsureSuccessStatusCode();
        return number;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, string number, string status, uint version, string note) =>
        UserAdminApi.SendAsync(client, HttpMethod.Post, $"{RequestApi.RequestsPath}/{number}/status", token, new { status, version, resolutionNote = note });

    private static async Task<string?> ErrorOf(HttpResponseMessage response, string field)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("errors").TryGetProperty(field, out var messages) ? messages[0].GetString() : null;
    }

    /// <summary>Fails the completion only, after the audit handler has written its entry.</summary>
    private sealed class FailingOnCompletion : IDomainEventSubscriber<RequestStatusChanged>
    {
        public Task HandleAsync(RequestStatusChanged domainEvent, CancellationToken cancellationToken) =>
            domainEvent.Status == "completed"
                ? throw new InvalidOperationException("test failure after the audit entry")
                : Task.CompletedTask;
    }
}
