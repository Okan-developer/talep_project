using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TalepYonetim.Notifications.Infrastructure;

/// <summary>Spec 0029, S3: the notification cleanup can be switched off (on by default).</summary>
public sealed class NotificationCleanupOptions
{
    public const string Section = "Notifications:Cleanup";

    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Spec 0029 (B-34): deletes the notifications read over 90 days ago — a minute after start, then every day (S3).
/// Unread ones stay, however old (S2). A failed run only warns; the next one tries again. It logs how many went,
/// never whose or what. Stopping the app cancels a run (G4). The same shape as <c>RefreshTokenCleanup</c> (spec 0027).
/// </summary>
public sealed partial class NotificationCleanup(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    IOptions<NotificationCleanupOptions> options,
    ILogger<NotificationCleanup> logger) : BackgroundService
{
    public static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    /// <summary>A read notification is kept this long after it was read (S1, G1: exactly 90 days still stays).</summary>
    public static readonly TimeSpan ReadRetention = TimeSpan.FromDays(90);

    /// <summary>
    /// Spec 0029, CB-1 / CB-2: deletes every notification, of every user, read more than <see cref="ReadRetention"/>
    /// before <paramref name="now"/>; an unread one has no read time and is never chosen. Returns how many went.
    /// </summary>
    public static Task<int> DeleteOldReadAsync(NotificationsDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var readBefore = now - ReadRetention;
        return db.Notifications.Where(n => n.ReadAt < readBefore).ExecuteDeleteAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        try
        {
            await Task.Delay(FirstRunDelay, timeProvider, stoppingToken);
            while (true)
            {
                await RunOnceAsync(stoppingToken);
                await Task.Delay(Interval, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // the app is stopping
        }
    }

    private async Task RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NotificationsDbContext>();
            var deleted = await DeleteOldReadAsync(db, timeProvider.GetUtcNow(), stoppingToken);
            Deleted(logger, deleted);
        }
#pragma warning disable CA1031 // a failed run must not stop the app; the next run tries again (spec 0029, S3)
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Failed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification cleanup deleted {Count} notifications read over 90 days ago")]
    private static partial void Deleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Notification cleanup failed; the next run tries again")]
    private static partial void Failed(ILogger logger, Exception exception);
}
