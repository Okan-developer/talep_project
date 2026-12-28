using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace TalepYonetim.Identity.Infrastructure;

/// <summary>Spec 0027, K7: the refresh token cleanup can be switched off (on by default).</summary>
public sealed class RefreshTokenCleanupOptions
{
    public const string Section = "Identity:RefreshTokenCleanup";

    public bool Enabled { get; set; } = true;
}

/// <summary>
/// Spec 0027 (B-7): deletes the refresh tokens of sessions that ended over 7 days ago — a minute after start, then
/// every day (R-3). A failed run only warns; the next one tries again (R-4). It logs how many rows went, never a
/// token, hash or user (R-5). Stopping the app cancels a run (G4).
/// </summary>
public sealed partial class RefreshTokenCleanup(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    IOptions<RefreshTokenCleanupOptions> options,
    ILogger<RefreshTokenCleanup> logger) : BackgroundService
{
    public static readonly TimeSpan FirstRunDelay = TimeSpan.FromMinutes(1);

    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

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
            var store = scope.ServiceProvider.GetRequiredService<RefreshTokenStore>();
            var deleted = await store.DeleteEndedAsync(timeProvider.GetUtcNow(), stoppingToken);
            Deleted(logger, deleted);
        }
#pragma warning disable CA1031 // a failed run must not stop the app; the next run tries again (spec 0027, R-4)
        catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            Failed(logger, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Refresh token cleanup deleted {Count} rows of ended sessions")]
    private static partial void Deleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refresh token cleanup failed; the next run tries again")]
    private static partial void Failed(ILogger logger, Exception exception);
}
