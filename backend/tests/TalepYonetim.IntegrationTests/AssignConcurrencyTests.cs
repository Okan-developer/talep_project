using System.Net;
using Npgsql;
using Shouldly;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0010, AC-8 (R-7): an assignment never overwrites a change it did not see.</summary>
[Trait("Category", "Integration")]
public sealed class AssignConcurrencyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task AnAssignmentFromAScreenReadBeforeAReassignment_IsRefused_AndChangesNothing()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var staleVersion = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);
        (await RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, staleVersion)).EnsureSuccessStatusCode();
        var before = await RequestApi.FootprintAsync(connectionString, number);

        using var response = await RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Bora.Id, staleVersion);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await UserAdminApi.CodeOf(response)).ShouldBe("request_changed");
        (await UserAdminApi.DetailOf(response)).ShouldBe("Talep bu arada değişti. Güncel hâli gösteriliyor.");
        (await RequestApi.FootprintAsync(connectionString, number)).ShouldBe(before);
    }

    [Fact]
    public async Task TwoManagersAssigningAtOnce_OnlyOneIsApplied_AndTheHistoryHasOneAssignment()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, secondManager) = await RequestApi.SignedInNamedAsync(
            host, client, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");

        for (var round = 0; round < 5; round++)
        {
            var number = await RequestApi.CreateAsync(client, scene.Requester.Token, $"Yarış {round}");
            var version = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);

            var responses = await Task.WhenAll(
                RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, version),
                RequestApi.AssignAsync(client, secondManager, number, scene.Bora.Id, version));

            responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
            var winner = responses[0].StatusCode == HttpStatusCode.OK ? scene.Ayse.Id : scene.Bora.Id;
            (await RequestApi.ScalarAsync<Guid>(connectionString, $"SELECT assignee_id FROM requests.request WHERE number = '{number}'"))
                .ShouldBe(winner);
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind = 'Assigned'"))
                .ShouldBe(1);
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM audit.audit_log a JOIN requests.request r ON r.id = a.subject_id WHERE r.number = '{number}' AND a.action = 'RequestAssigned'"))
                .ShouldBe(1);
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TwoAssignmentsPastTheVersionCheck_OnlyTheFirstUpdateWins_TheOtherIsRefusedAtTheUpdate()
    {
        // Both requests read the same version and pass the early check, then wait on the row: the second
        // UPDATE finds the row changed by the first and touches nothing (xmin row version; plan 0010,
        // Risk 5; review round 1 M-2). The lock makes the overlap certain, not a matter of timing.
        var ct = TestContext.Current.CancellationToken;
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var scene = await UnitScene.CreateAsync(host, client);
        var (_, secondManager) = await RequestApi.SignedInNamedAsync(
            host, client, "İkinci Yönetici", "ikinci@test.local", RequestApi.ItSoftware, "ItUnitManager");
        var number = await RequestApi.CreateAsync(client, scene.Requester.Token);
        var version = await RequestApi.VersionOfAsync(client, scene.Manager.Token, number);

        await using var blocker = new NpgsqlConnection(connectionString);
        await blocker.OpenAsync(ct);
        await using var hold = await blocker.BeginTransactionAsync(ct);
        await using (var lockRow = new NpgsqlCommand($"SELECT 1 FROM requests.request WHERE number = '{number}' FOR UPDATE", blocker, hold))
        {
            await lockRow.ExecuteNonQueryAsync(ct);
        }

        var first = RequestApi.AssignAsync(client, scene.Manager.Token, number, scene.Ayse.Id, version);
        var second = RequestApi.AssignAsync(client, secondManager, number, scene.Bora.Id, version);
        await WaitForLockWaitersAsync(connectionString, 2, ct);
        await hold.CommitAsync(ct); // releases the row without changing it

        var responses = await Task.WhenAll(first, second);
        try
        {
            responses.Select(r => r.StatusCode).Order().ShouldBe([HttpStatusCode.OK, HttpStatusCode.Conflict]);
            var refused = responses.Single(r => r.StatusCode == HttpStatusCode.Conflict);
            (await UserAdminApi.CodeOf(refused)).ShouldBe("request_changed");
            (await RequestApi.ScalarAsync<long>(
                connectionString,
                $"SELECT count(*) FROM requests.request_history h JOIN requests.request r ON r.id = h.request_id WHERE r.number = '{number}' AND h.kind = 'Assigned'"))
                .ShouldBe(1);
            (await RequestApi.ScalarAsync<long>(connectionString, "SELECT count(*) FROM audit.audit_log WHERE action = 'RequestAssigned'"))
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

    /// <summary>Waits until <paramref name="count"/> sessions of this database wait on a lock.</summary>
    private static async Task WaitForLockWaitersAsync(string connectionString, int count, CancellationToken ct)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (true)
        {
            var waiting = await RequestApi.ScalarAsync<long>(
                connectionString,
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
            if (waiting >= count)
            {
                return;
            }

            DateTimeOffset.UtcNow.ShouldBeLessThan(deadline, $"timed out waiting for {count} lock waiters");
            await Task.Delay(50, ct);
        }
    }
}
