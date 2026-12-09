using System.Net;
using Npgsql;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0011, AC-8 (R-6): a status change never overwrites a change it did not see.</summary>
[Trait("Category", "Integration")]
public sealed class ChangeStatusConcurrencyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AChangeFromAScreenReadBeforeAnotherChange_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var staleVersion = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);
        (await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", staleVersion)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "completed", staleVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UserAdminApi.CodeOf(response)).ShouldBe("request_changed");
        (await UserAdminApi.DetailOf(response)).ShouldBe("Talep bu arada değişti. Güncel hâli gösteriliyor.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task TwoChangesAtOnce_OnlyOneIsApplied_AndTheHistoryHasOneLine()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);

        for (var round = 0; round < 5; round++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yarış {round}");
            (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
            var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);

            var responses = await Task.WhenAll(
                RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", version),
                RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", version));

            responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
            (await StartedLinesAsync(connectionString, number)).ShouldBe(1);
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM audit.audit_log a JOIN requests.request r ON r.id = a.subject_id WHERE r.number = '{number}' AND a.action = 'RequestStatusChanged' AND a.details LIKE '%→ inProgress'"))
                .ShouldBe(1);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TwoChangesPastTheVersionCheck_OnlyTheFirstUpdateWins_TheOtherIsRefusedAtTheUpdate()
    {
        // Both requests read the same version and pass the early check, then wait on the row: the second UPDATE
        // finds the row changed by the first and touches nothing (plan 0011, Risk 3; the 0010 lock pattern).
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        (await RequestApi.AssignFreshAsync(client, scene.Manager.Token, number, scene.Ayse.Id)).EnsureSuccessStatusCode();
        var version = await RequestApi.VersionOfAsync(client, scene.Ayse.Token, number);

        await using var blocker = new NpgsqlConnection(connectionString);
        await blocker.OpenAsync(ct);
        await using var hold = await blocker.BeginTransactionAsync(ct);
        await using (var lockRow = new NpgsqlCommand($"SELECT 1 FROM requests.request WHERE number = '{number}' FOR UPDATE", blocker, hold))
        {
            await lockRow.ExecuteNonQueryAsync(ct);
        }

        var first = RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", version);
        var second = RequestApi.ChangeStatusAsync(client, scene.Ayse.Token, number, "inProgress", version);
        await RequestApi.WaitForLockWaitersAsync(connectionString, 2, ct);
        await hold.CommitAsync(ct); // releases the row without changing it

        var responses = await Task.WhenAll(first, second);
        try
        {
            responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
            (await UserAdminApi.CodeOf(responses.Single(r => r.StatusCode == HttpStatusCode.Conflict))).ShouldBe("request_changed");
            (await StartedLinesAsync(connectionString, number)).ShouldBe(1);
            (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestStatusChanged' AND details LIKE '%→ inProgress'"))
                .ShouldBe(1);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static Task<long> StartedLinesAsync(string connectionString, string number) =>
        RequestApi.ScalarAsync<long>(
            connectionString,
            $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind = 'Started'");
}
