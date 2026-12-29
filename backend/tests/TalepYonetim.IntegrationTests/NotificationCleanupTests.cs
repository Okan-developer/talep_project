using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Shouldly;
using TalepYonetim.Notifications.Infrastructure;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0029 (B-34): notifications read over 90 days ago are deleted, once a minute after start and then daily;
/// unread ones stay, however old.
/// </summary>
[Trait("Category", "Integration")]
public sealed class NotificationCleanupTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string CleanupCategory = "TalepYonetim.Notifications.Infrastructure.NotificationCleanup";
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);

    [Fact]
    public async Task DeleteOldRead_RemovesNotificationsReadOverNinetyDaysAgo_OfEveryUser()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        var userId = await host.SeedUserAsync("okur@test.local", "Requester");
        var otherId = await host.SeedUserAsync("diger@test.local", "Requester");
        var oldRead = Now - Retention - TimeSpan.FromSeconds(1);
        await InsertAsync(connectionString, userId, "Eski 1", oldRead - TimeSpan.FromDays(10), oldRead);
        await InsertAsync(connectionString, userId, "Eski 2", oldRead - TimeSpan.FromDays(400), oldRead - TimeSpan.FromDays(300));
        await InsertAsync(connectionString, otherId, "Eski 3", oldRead, oldRead);

        var deleted = await DeleteOldReadAsync(host, Now);

        deleted.ShouldBe(3);
        (await TitlesAsync(connectionString)).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteOldRead_KeepsTheBoundary_RecentlyRead_AndEveryUnread()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        var userId = await host.SeedUserAsync("okur@test.local", "Requester");
        await InsertAsync(connectionString, userId, "Sınırda", Now - TimeSpan.FromDays(200), Now - Retention); // read exactly 90 days ago
        await InsertAsync(connectionString, userId, "Eski olay, yeni okundu", Now - TimeSpan.FromDays(500), Now - TimeSpan.FromDays(1));
        await InsertAsync(connectionString, userId, "Çok eski okunmamış", Now - TimeSpan.FromDays(1000), readAt: null);
        await InsertAsync(connectionString, userId, "Yeni okunmamış", Now - TimeSpan.FromHours(1), readAt: null);

        var deleted = await DeleteOldReadAsync(host, Now);

        deleted.ShouldBe(0);
        (await TitlesAsync(connectionString)).ShouldBe(
            ["Sınırda", "Eski olay, yeni okundu", "Çok eski okunmamış", "Yeni okunmamış"], ignoreOrder: true);
    }

    [Fact]
    public async Task AfterCleanup_TheListShowsTheRest_AndTheUnreadCountIsUnchanged()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        await using var host = new AuthTestHost(connectionString);
        using var client = host.CreateHttpsClient();
        var (userId, token) = await RequestApi.SignedInUserAsync(host, client, "okur@test.local");
        await InsertAsync(connectionString, userId, "Okunmamış eski", Now - TimeSpan.FromDays(300), readAt: null);
        await InsertAsync(connectionString, userId, "Silinecek", Now - TimeSpan.FromDays(200), Now - TimeSpan.FromDays(150));
        await InsertAsync(connectionString, userId, "Okunmuş yeni", Now - TimeSpan.FromDays(20), Now - TimeSpan.FromDays(10));
        await InsertAsync(connectionString, userId, "Okunmamış yeni", Now - TimeSpan.FromDays(2), readAt: null);
        var unreadBefore = await NotificationApi.UnreadCountAsync(client, token);

        (await DeleteOldReadAsync(host, Now)).ShouldBe(1);

        using var page = await NotificationApi.ListAsync(client, token);
        NotificationApi.TitlesOf(page).ShouldBe(["Okunmamış yeni", "Okunmuş yeni", "Okunmamış eski"]);
        page.RootElement.GetProperty("totalCount").GetInt32().ShouldBe(3);
        unreadBefore.ShouldBe(2);
        (await NotificationApi.UnreadCountAsync(client, token)).ShouldBe(2);
    }

    [Fact]
    public async Task Cleanup_RunsOneMinuteAfterStart_ThenEveryDay()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new TimerCountingClock(Now);
        var logs = new LogCapture();
        await using var host = new AuthTestHost(connectionString, time: time, testServices: services => Enable(services, logs));
        var userId = await host.SeedUserAsync("okur@test.local", "Requester");
        var otherId = await host.SeedUserAsync("diger@test.local", "Requester");
        var oldRead = Now - Retention - TimeSpan.FromDays(1);
        await InsertAsync(connectionString, userId, "Eski 1", oldRead, oldRead);
        await InsertAsync(connectionString, userId, "Eski 2", oldRead, oldRead);
        await InsertAsync(connectionString, otherId, "Eski 3", oldRead, oldRead);
        await InsertAsync(connectionString, userId, "Kalan", Now - TimeSpan.FromDays(5), readAt: null);

        await time.WaitForTimersAsync(NotificationCleanup.FirstRunDelay, 1);
        time.Advance(TimeSpan.FromSeconds(59));
        await Task.Delay(300, TestContext.Current.CancellationToken); // "not yet" can only miss, never flake
        (await TitlesAsync(connectionString)).Count.ShouldBe(4);
        RunLines(logs).ShouldBeEmpty();

        time.Advance(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => RunLines(logs).Count >= 1, "the first cleanup run");
        (await TitlesAsync(connectionString)).ShouldBe(["Kalan"]);

        // a notification that crosses the line in the meantime goes with the next daily run, not before
        await InsertAsync(connectionString, otherId, "Sonra eskiyen", oldRead, time.GetUtcNow() - Retention + TimeSpan.FromHours(1));
        await time.WaitForTimersAsync(NotificationCleanup.Interval, 1);
        time.Advance(TimeSpan.FromDays(1) - TimeSpan.FromSeconds(1));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        RunLines(logs).Count.ShouldBe(1);
        time.Advance(TimeSpan.FromSeconds(1));
        await WaitForAsync(() => RunLines(logs).Count >= 2, "the second cleanup run");
        (await TitlesAsync(connectionString)).ShouldBe(["Kalan"]);

        // CB-5: each run says how many it deleted, and nothing of whom or what
        var lines = RunLines(logs);
        lines[0].ShouldContain(" 3 ");
        lines[1].ShouldContain(" 1 ");
        foreach (var line in logs.Lines.Where(l => l.Contains(CleanupCategory, StringComparison.Ordinal)))
        {
            line.ShouldNotContain(userId.ToString());
            line.ShouldNotContain(otherId.ToString());
            line.ShouldNotContain("TLP-");
            line.ShouldNotContain("Eski");
        }
    }

    [Fact]
    public async Task Cleanup_Disabled_NeverWaits_NorRuns()
    {
        var connectionString = await postgres.CreateDatabaseAsync();
        var time = new TimerCountingClock(Now);
        var logs = new LogCapture();
        await using var host = new AuthTestHost(connectionString, time: time, testServices: logs.AddTo);
        var userId = await host.SeedUserAsync("okur@test.local", "Requester");
        var oldRead = Now - Retention - TimeSpan.FromDays(1);
        await InsertAsync(connectionString, userId, "Eski", oldRead, oldRead);
        await Task.Delay(300, TestContext.Current.CancellationToken); // room for a wait that must not come

        time.TimersCreated(NotificationCleanup.FirstRunDelay).ShouldBe(0);
        time.Advance(TimeSpan.FromDays(3));
        await Task.Delay(300, TestContext.Current.CancellationToken);

        (await TitlesAsync(connectionString)).ShouldBe(["Eski"]);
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

        await time.WaitForTimersAsync(NotificationCleanup.FirstRunDelay, 1);
        time.Advance(TimeSpan.FromMinutes(1));
        await WaitForAsync(() => WarningLines(logs).Count >= 1, "a cleanup warning");
        using var status = await AuthClient.GetWithTokenAsync(client, "/api/system/status", host.CreateAccessToken("Requester"));
        status.StatusCode.ShouldBe(HttpStatusCode.OK); // the API keeps answering
        await time.WaitForTimersAsync(NotificationCleanup.Interval, 1);
        time.Advance(TimeSpan.FromDays(1));
        await WaitForAsync(() => WarningLines(logs).Count >= 2, "a second cleanup warning");
    }

    private static void Enable(IServiceCollection services, LogCapture logs)
    {
        logs.AddTo(services);
        services.Configure<NotificationCleanupOptions>(options => options.Enabled = true);
    }

    /// <summary>Stores one notification for <paramref name="recipientId"/>, read at <paramref name="readAt"/> or unread.</summary>
    private static async Task InsertAsync(
        string connectionString, Guid recipientId, string title, DateTimeOffset occurredAt, DateTimeOffset? readAt)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "INSERT INTO notifications.notifications (id, recipient_id, kind, request_id, request_number, request_title, actor_name, occurred_at, read_at) "
            + "VALUES (@id, @recipient, 'AssignedToYou', @request, 'TLP-2026-000001', @title, 'Mert Yönetici', @at, @read)",
            connection);
        command.Parameters.AddWithValue("id", Guid.CreateVersion7());
        command.Parameters.AddWithValue("recipient", recipientId);
        command.Parameters.AddWithValue("request", Guid.CreateVersion7());
        command.Parameters.AddWithValue("title", title);
        command.Parameters.AddWithValue("at", occurredAt);
        command.Parameters.AddWithValue("read", readAt is null ? DBNull.Value : readAt.Value);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<int> DeleteOldReadAsync(AuthTestHost host, DateTimeOffset now)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
        return await NotificationCleanup.DeleteOldReadAsync(db, now, TestContext.Current.CancellationToken);
    }

    private static async Task<List<string>> TitlesAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand("SELECT request_title FROM notifications.notifications", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var titles = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            titles.Add(reader.GetString(0));
        }

        return titles;
    }

    private static List<string> RunLines(LogCapture logs) =>
        logs.Lines.Where(l => l.StartsWith($"Information {CleanupCategory}:", StringComparison.Ordinal)).ToList();

    private static List<string> WarningLines(LogCapture logs) =>
        logs.Lines.Where(l => l.StartsWith($"Warning {CleanupCategory}:", StringComparison.Ordinal)).ToList();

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
}
