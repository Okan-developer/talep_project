using System.Net;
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
}
