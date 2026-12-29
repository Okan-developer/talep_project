using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using TalepYonetim.Identity.Domain;
using TalepYonetim.Identity.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0027 (B-7): refresh tokens of sessions that ended over 7 days ago are deleted, once a minute after start and
/// then daily; live sessions and their rules are untouched. Sensitive area: Yetkilendirme.
/// </summary>
[Trait("Category", "Integration")]
public sealed class RefreshTokenCleanupTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string Email = "temizlik@test.local";
    private const string OtherEmail = "diger@test.local";
    private const string RefreshPath = "/api/auth/refresh";
    private const string CleanupCategory = "TalepYonetim.Identity.Infrastructure.RefreshTokenCleanup";
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task DeleteEnded_RemovesEveryRowOfSessionsEndedOverSevenDaysAgo()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        var userId = await host.SeedUserAsync(Email, "Requester");
        var endedAt = Now - RefreshToken.Lifetime - TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1); // ended 7 days + 1 s ago
        await InsertAsync(host, userId, endedAt, rotations: 2); // a rotated chain: 3 rows
        await InsertAsync(host, userId, endedAt, revoke: true); // logged out
        await InsertAsync(host, userId, endedAt); // never used

        var deleted = await DeleteEndedAsync(host, Now);

        deleted.ShouldBe(5);
        (await RowIdsAsync(host)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteEnded_KeepsTheBoundaryAndEveryRowOfLiveSessions()
    {
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync());
        var userId = await host.SeedUserAsync(Email, "Requester");
        var boundary = await InsertAsync(host, userId, Now - RefreshToken.Lifetime - TimeSpan.FromDays(7)); // ended exactly 7 days ago
        var liveRotated = await InsertAsync(host, userId, Now - TimeSpan.FromDays(1), rotations: 1);
        var liveLoggedOut = await InsertAsync(host, userId, Now - TimeSpan.FromDays(2), revoke: true);
        var endedRecently = await InsertAsync(host, userId, Now - RefreshToken.Lifetime - TimeSpan.FromDays(3), rotations: 1);

        var deleted = await DeleteEndedAsync(host, Now);

        deleted.ShouldBe(0);
        (await RowIdsAsync(host)).ShouldBe(
            boundary.Concat(liveRotated).Concat(liveLoggedOut).Concat(endedRecently),
            ignoreOrder: true);
    }

    [Fact]
    public async Task AfterCleanup_ALiveSessionRefreshes_AndReuseStillEndsIt()
    {
        var time = new FakeTimeProvider(Now);
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        await AuthClient.SignInAsync(client, Email); // a session that ends and is then deleted
        time.Advance(RefreshToken.Lifetime + TimeSpan.FromDays(8));
        var (_, first) = await AuthClient.SignInAsync(client, Email);
        using var rotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, first);
        var second = AuthClient.RefreshCookieOf(rotated)!;

        (await DeleteEndedAsync(host, time.GetUtcNow())).ShouldBe(1);

        using var refreshed = await AuthClient.PostWithCookieAsync(client, RefreshPath, second);
        refreshed.StatusCode.ShouldBe(HttpStatusCode.OK);
        var third = AuthClient.RefreshCookieOf(refreshed)!;
        using var reuse = await AuthClient.PostWithCookieAsync(client, RefreshPath, first);
        await AssertSessionExpiredAsync(reuse);
        using var newest = await AuthClient.PostWithCookieAsync(client, RefreshPath, third);
        await AssertSessionExpiredAsync(newest); // the reuse still ended the whole session
    }

    [Fact]
    public async Task AfterCleanup_APasswordChangeStillEndsOtherSessions()
    {
        var time = new FakeTimeProvider(Now);
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        await AuthClient.SignInAsync(client, Email);
        time.Advance(RefreshToken.Lifetime + TimeSpan.FromDays(8));
        var (accessA, refreshA) = await AuthClient.SignInAsync(client, Email);
        var (_, refreshB) = await AuthClient.SignInAsync(client, Email);

        (await DeleteEndedAsync(host, time.GetUtcNow())).ShouldBe(1);
        using var changed = await PasswordApi.ChangeAsync(client, accessA, refreshA, AuthTestHost.Password, "yepyeni-parola");

        changed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var b = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshB);
        await AssertSessionExpiredAsync(b);
        using var a = await AuthClient.PostWithCookieAsync(client, RefreshPath, refreshA);
        a.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task RefreshWithADeletedToken_SaysTheSessionExpired()
    {
        var time = new FakeTimeProvider(Now);
        await using var host = new AuthTestHost(await postgres.CreateDatabaseAsync(), time: time);
        await host.SeedUserAsync(Email, "Requester");
        using var client = host.CreateHttpsClient();
        var (_, first) = await AuthClient.SignInAsync(client, Email);
        using var rotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, first);
        var second = AuthClient.RefreshCookieOf(rotated)!;
        time.Advance(RefreshToken.Lifetime + TimeSpan.FromDays(8));

        (await DeleteEndedAsync(host, time.GetUtcNow())).ShouldBe(2);

        using var withRotated = await AuthClient.PostWithCookieAsync(client, RefreshPath, first);
        await AssertSessionExpiredAsync(withRotated);
        using var withLast = await AuthClient.PostWithCookieAsync(client, RefreshPath, second);
        await AssertSessionExpiredAsync(withLast);
    }

    [Fact]
    public async Task Cleanup_RunsOneMinuteAfterStart_ThenEveryDay()
    {
        var time = new TimerCountingClock(Now);
        var logs = new LogCapture();
        await using var host = new AuthTestHost(
            await postgres.CreateDatabaseAsync(), time: time, testServices: services => Enable(services, logs));
        var userId = await host.SeedUserAsync(Email, "Requester");
        var otherId = await host.SeedUserAsync(OtherEmail, "Requester");
        var endedAt = Now - RefreshToken.Lifetime - TimeSpan.FromDays(8);
        await InsertAsync(host, userId, endedAt, rotations: 1);
        await InsertAsync(host, otherId, endedAt);
        var live = await InsertAsync(host, userId, Now);
        var hashes = await HashesAsync(host); // review r1 L-2: the deleted rows' hashes too

        await time.WaitForTimersAsync(RefreshTokenCleanup.FirstRunDelay, 1);
        time.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(300, TestContext.Current.CancellationToken); // "not yet" can only miss, never flake
        (await RowIdsAsync(host)).Count.ShouldBe(4);
        RunLines(logs).ShouldBeEmpty();

        time.Advance(TimeSpan.FromSeconds(1));
        await WaitForRunsAsync(logs, 1);
        (await RowIdsAsync(host)).ShouldBe(live);

        // a session that ends in the meantime is deleted by the next daily run, not before
        var endedSince = await InsertAsync(host, otherId, time.GetUtcNow() - RefreshToken.Lifetime - TimeSpan.FromDays(7) - TimeSpan.FromHours(1));
        hashes.AddRange(await HashesOfAsync(host, endedSince));
        await time.WaitForTimersAsync(RefreshTokenCleanup.Interval, 1);
        time.Advance(TimeSpan.FromDays(1) - TimeSpan.FromSeconds(1));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        RunLines(logs).Count.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitForRunsAsync(logs, 2);
        (await RowIdsAsync(host)).ShouldBe(live);

        // AC-6: each run says how many rows it deleted, and nothing secret
        var lines = RunLines(logs);
        lines[0].ShouldContain(" 3 ");
        lines[1].ShouldContain(" 1 ");
        foreach (var line in logs.Lines.Where(l => l.Contains(CleanupCategory, StringComparison.Ordinal)))
        {
            line.ShouldNotContain(userId.ToString());
            line.ShouldNotContain(otherId.ToString());
            line.ShouldNotContain(Email);
            foreach (var hash in hashes)
            {
                line.ShouldNotContain(hash);
            }
        }
    }

    [Fact]
    public async Task Cleanup_Disabled_NeverRuns()
    {
        var time = new FakeTimeProvider(Now);
        var logs = new LogCapture();
        await using var host = new AuthTestHost(
            await postgres.CreateDatabaseAsync(), time: time, testServices: logs.AddTo);
        var userId = await host.SeedUserAsync(Email, "Requester");
        var ended = await InsertAsync(host, userId, Now - RefreshToken.Lifetime - TimeSpan.FromDays(8));

        time.Advance(TimeSpan.FromDays(3));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        (await RowIdsAsync(host)).ShouldBe(ended);
        RunLines(logs).ShouldBeEmpty();
    }

    [Fact]
    public async Task Cleanup_WithoutDatabase_WarnsAndTriesAgainNextDay()
    {
        var time = new TimerCountingClock(Now);
        var logs = new LogCapture();
        await using var host = new AuthTestHost(
            StartupFailureGuardTests.UnreachableDatabase,
            time: time,
            testServices: services => Enable(services, logs),
            allowStartupDatabaseFailure: true);
        using var client = host.CreateHttpsClient();

        await time.WaitForTimersAsync(RefreshTokenCleanup.FirstRunDelay, 1);
        time.Advance(TimeSpan.FromMinutes(1));
        await WaitForWarningsAsync(logs, 1);
        using var status = await AuthClient.GetWithTokenAsync(client, "/api/system/status", host.CreateAccessToken("Requester"));
        status.StatusCode.ShouldBe(HttpStatusCode.OK); // the API keeps answering
        await time.WaitForTimersAsync(RefreshTokenCleanup.Interval, 1);
        time.Advance(TimeSpan.FromDays(1));
        await WaitForWarningsAsync(logs, 2);

        WarningLines(logs).ShouldAllBe(line => !line.Contains("secret-pw"));
    }

    private static void Enable(IServiceCollection services, LogCapture logs)
    {
        logs.AddTo(services);
        services.Configure<RefreshTokenCleanupOptions>(options => options.Enabled = true);
    }

    /// <summary>A session started at <paramref name="signedInAt"/>: its first token, then <paramref name="rotations"/> successors.</summary>
    private static async Task<List<Guid>> InsertAsync(
        AuthTestHost host, Guid userId, DateTimeOffset signedInAt, int rotations = 0, bool revoke = false)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        var token = RefreshToken.StartFamily(userId, TokenService.Hash(TokenService.NewRefreshTokenValue()), signedInAt);
        db.RefreshTokens.Add(token);
        var ids = new List<Guid> { token.Id };
        for (var i = 0; i < rotations; i++)
        {
            token = token.Rotate(TokenService.Hash(TokenService.NewRefreshTokenValue()), signedInAt + TimeSpan.FromMinutes(15 * (i + 1)));
            db.RefreshTokens.Add(token);
            ids.Add(token.Id);
        }

        if (revoke)
        {
            token.Revoke(signedInAt + TimeSpan.FromHours(1));
        }

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return ids;
    }

    private static async Task<int> DeleteEndedAsync(AuthTestHost host, DateTimeOffset now)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RefreshTokenStore>().DeleteEndedAsync(now, TestContext.Current.CancellationToken);
    }

    private static async Task<List<Guid>> RowIdsAsync(AuthTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await db.RefreshTokens.AsNoTracking().Select(t => t.Id).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> HashesAsync(AuthTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await db.RefreshTokens.AsNoTracking().Select(t => t.TokenHash).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> HashesOfAsync(AuthTestHost host, List<Guid> ids)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        return await db.RefreshTokens.AsNoTracking().Where(t => ids.Contains(t.Id)).Select(t => t.TokenHash).ToListAsync(TestContext.Current.CancellationToken);
    }

    private static List<string> RunLines(LogCapture logs) =>
        logs.Lines.Where(l => l.StartsWith($"Information {CleanupCategory}:", StringComparison.Ordinal)).ToList();

    private static List<string> WarningLines(LogCapture logs) =>
        logs.Lines.Where(l => l.StartsWith($"Warning {CleanupCategory}:", StringComparison.Ordinal)).ToList();

    private static Task WaitForRunsAsync(LogCapture logs, int count) => WaitForAsync(() => RunLines(logs).Count >= count, $"{count} cleanup run(s)");

    private static Task WaitForWarningsAsync(LogCapture logs, int count) => WaitForAsync(() => WarningLines(logs).Count >= count, $"{count} cleanup warning(s)");

    /// <summary>Waits (at most 10 s) for the background run the fake clock released.</summary>
    private static async Task WaitForAsync(Func<bool> condition, string what)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (!condition())
        {
            DateTimeOffset.UtcNow.ShouldBeLessThan(deadline, $"timed out waiting for {what}");
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
    }

    private static async Task AssertSessionExpiredAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("code").GetString().ShouldBe("session_expired");
    }
}

/// <summary>
/// A fake clock that counts the timers created with each due time, so a test advances only after the background
/// cleanup registered its wait: <c>ExecuteAsync</c> starts on the thread pool, and the next wait is registered after
/// the run's log line (review r1 L-1).
/// </summary>
internal sealed class TimerCountingClock(DateTimeOffset start) : FakeTimeProvider(start)
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<TimeSpan, int> _created = new();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period); // counted once it is set (review r2 L2-1)
        _created.AddOrUpdate(dueTime, 1, (_, count) => count + 1);
        return timer;
    }

    /// <summary>How many timers due after <paramref name="dueTime"/> were created so far (spec 0029: none when disabled).</summary>
    public int TimersCreated(TimeSpan dueTime) => _created.GetValueOrDefault(dueTime);

    /// <summary>Waits (at most 10 s) until <paramref name="count"/> timers due after <paramref name="dueTime"/> exist.</summary>
    public async Task WaitForTimersAsync(TimeSpan dueTime, int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(10);
        while (_created.GetValueOrDefault(dueTime) < count)
        {
            DateTimeOffset.UtcNow.ShouldBeLessThan(deadline, $"timed out waiting for {count} timer(s) due after {dueTime}");
            await Task.Delay(20, TestContext.Current.CancellationToken);
        }
    }
}
