using System.Net;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>Spec 0007, AC-7 (R-6): a password change ends the user's other sessions and keeps the one that made it.</summary>
[Trait("Category", "Integration")]
public sealed class PasswordChangeSessionTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "oturumlar@test.local";
    private const string OtherEmail = "baskasi@test.local";
    private const string RefreshPath = "/api/auth/refresh";

    [Fact]
    public async Task TheOtherSession_CanNoLongerRefresh_TheChangingSessionCan()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (accessA, refreshA) = await AuthClient.SignInAsync(client, Email);
        var (_, refreshB) = await AuthClient.SignInAsync(client, Email);
        var (_, someoneElse) = await AuthClient.SignInAsync(client, OtherEmail);

        using var changed = await PasswordApi.ChangeAsync(client, accessA, refreshA, AuthTestHost.Password, "yepyeni-parola");
        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var b = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshB);
        b.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var a = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshA);
        a.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var other = await AuthClient.PostWithCookieAsync(client, RefreshPath, someoneElse);
        other.StatusCode.ShouldBe(HttpStatusCode.OK); // only the changing user's sessions end
    }

    [Fact]
    public async Task ARotatedChangingSession_IsStillKept()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (_, first) = await AuthClient.SignInAsync(client, Email);
        using var rotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, first);
        var current = AuthClient.RefreshCookieOf(rotated)!;
        var access = await AuthClient.AccessTokenOf(rotated);

        using var changed = await PasswordApi.ChangeAsync(client, access, current, AuthTestHost.Password, "yepyeni-parola");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var again = await AuthClient.PostWithCookieAsync(client, RefreshPath, current);
        again.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AChangeCarryingTheJustRotatedCookie_KeepsItsFamily_AndEndsTheOthers()
    {
        // Review round 1, F-1: another tab rotated the cookie while this request was on its way.
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (_, stale) = await AuthClient.SignInAsync(client, Email);
        var (_, refreshB) = await AuthClient.SignInAsync(client, Email);
        using var rotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, stale);
        var successor = AuthClient.RefreshCookieOf(rotated)!;
        var access = await AuthClient.AccessTokenOf(rotated);

        using var changed = await PasswordApi.ChangeAsync(client, access, stale, AuthTestHost.Password, "yepyeni-parola");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var kept = await AuthClient.PostWithCookieAsync(client, RefreshPath, successor);
        kept.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var b = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshB);
        b.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(30, HttpStatusCode.OK)] // rotated within the grace: another tab, the session is kept
    [InlineData(31, HttpStatusCode.Unauthorized)] // older: a reuse signal, every session ends
    public async Task ARotatedCookie_KeepsItsFamily_OnlyWithinTheGrace(int secondsSinceRotation, HttpStatusCode successorAfter)
    {
        // Review round 2, F2-1: a stolen cookie refreshed elsewhere leaves the victim a stale one; a
        // password change carrying it must not keep the thief's successor.
        RefreshTokenStore.RotationGrace.ShouldBe(TimeSpan.FromSeconds(30));
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var host = await StartAsync(time);
        using var client = host.CreateHttpsClient();
        var (access, stale) = await AuthClient.SignInAsync(client, Email);
        var (_, refreshB) = await AuthClient.SignInAsync(client, Email);
        using var rotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, stale);
        var successor = AuthClient.RefreshCookieOf(rotated)!;
        time.Advance(TimeSpan.FromSeconds(secondsSinceRotation));

        using var changed = await PasswordApi.ChangeAsync(client, access, stale, AuthTestHost.Password, "yepyeni-parola");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var next = await AuthClient.PostWithCookieAsync(client, RefreshPath, successor);
        next.StatusCode.ShouldBe(successorAfter);
        using var b = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshB);
        b.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task WithoutTheSessionCookie_EverySessionEnds()
    {
        await using var host = await StartAsync();
        using var client = host.CreateHttpsClient();
        var (access, refresh) = await AuthClient.SignInAsync(client, Email);

        using var changed = await PasswordApi.ChangeAsync(client, access, null, AuthTestHost.Password, "yepyeni-parola");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var after = await AuthClient.PostWithCookieAsync(client, RefreshPath, refresh);
        after.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<AuthTestHost> StartAsync(FakeTimeProvider? time = null)
    {
        var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        await host.SeedUserAsync(Email, "Requester");
        await host.SeedUserAsync(OtherEmail, "Requester");
        return host;
    }
}
