using System.Net;
using Shouldly;
using static TalepYonetim.IntegrationTests.UserAdminApi;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Backlog B-15 and B-20 (bug fix): a password change that races another write to the same user never ends
/// in a server error. Each round starts both requests together so they meet inside the handler.
/// </summary>
[Trait("Category", "Integration")]
public sealed class PasswordChangeConcurrencyTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const int Rounds = 10;
    private const string Email = "ayse@test.local";

    [Fact]
    public async Task TwoSessionsChangingThePasswordAtOnce_OneSucceeds_TheOtherIsToldTheCurrentPasswordIsWrong()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        await SeedNamedUserAsync(host, "Ayşe Yılmaz", Email, Accounting, "Requester");
        var (accessA, refreshA) = await AuthClient.SignInAsync(client, Email);
        var (accessB, refreshB) = await AuthClient.SignInAsync(client, Email);
        var current = AuthTestHost.Password;

        for (var round = 0; round < Rounds; round++)
        {
            var nextA = $"parola-a-{round:D2}";
            var nextB = $"parola-b-{round:D2}";
            var responses = await Task.WhenAll(
                PasswordApi.ChangeAsync(client, accessA, refreshA, current, nextA),
                PasswordApi.ChangeAsync(client, accessB, refreshB, current, nextB));

            responses.Select(r => r.StatusCode).ShouldNotContain(HttpStatusCode.InternalServerError, $"round {round}");
            responses.Count(r => r.StatusCode == HttpStatusCode.NoContent).ShouldBe(1, $"round {round}");
            var loser = responses.Single(r => r.StatusCode != HttpStatusCode.NoContent);
            loser.StatusCode.ShouldBe(HttpStatusCode.BadRequest, $"round {round}");
            (await PasswordApi.FieldErrorOf(loser, "currentPassword")).ShouldBe("Mevcut parola hatalı.", $"round {round}");
            current = responses[0].StatusCode == HttpStatusCode.NoContent ? nextA : nextB;
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        using var signIn = await AuthClient.LoginAsync(client, Email, current);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task APasswordChange_AndAnAdministratorsEditAtOnce_BothSucceed()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        using var client = host.CreateHttpsClient();
        var (_, adminToken) = await SignedInAdminAsync(host, client);
        var id = await SeedNamedUserAsync(host, "Ayşe Yılmaz", Email, Accounting, "Requester");
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);
        var current = AuthTestHost.Password;

        for (var round = 0; round < Rounds; round++)
        {
            var next = $"yeni-parola-{round:D2}";
            var version = await VersionOfAsync(client, adminToken, id);
            var change = PasswordApi.ChangeAsync(client, access, refresh, current, next);
            var save = UpdateAsync(client, adminToken, id, EditBody($"Ayşe Deneme {round:D2}", Accounting, ["Requester"], version));
            using var changed = await change;
            using var saved = await save;

            changed.StatusCode.ShouldBe(HttpStatusCode.NoContent, $"round {round}: {await changed.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");
            saved.StatusCode.ShouldBe(HttpStatusCode.OK, $"round {round}");
            current = next;
        }

        using var detail = await GetJsonAsync(client, $"{UsersPath}/{id}", adminToken);
        detail.RootElement.GetProperty("fullName").GetString().ShouldBe($"Ayşe Deneme {Rounds - 1:D2}");
        using var signIn = await AuthClient.LoginAsync(client, Email, current);
        signIn.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
