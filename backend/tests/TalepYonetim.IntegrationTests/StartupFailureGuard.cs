using System.Collections.Concurrent;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Spec 0014 (B-29): the API only logs a failed startup migration or demo seed and starts anyway (spec 0001,
/// AC-5). In a test that log reaches nobody, and the test later fails with "relation ... does not exist". The
/// guard listens for that log event on the test host and, once the host has started, fails the start with the
/// original exception. A test that starts without a database on purpose passes <c>allowFailure</c>.
/// </summary>
public sealed class StartupFailureGuard : ILoggerProvider
{
    /// <summary>
    /// The name of the API's startup log event (Program.cs, <c>StartupLog.MigrationFailed</c>; the source-generated
    /// event takes the method's name). A rename turns <see cref="StartupFailureGuardTests"/> red.
    /// </summary>
    public const string MigrationFailedEvent = "MigrationFailed";

    private readonly ConcurrentQueue<Exception> _failures = new();

    /// <summary>The exceptions the API logged as a failed startup migration or seed.</summary>
    public IReadOnlyCollection<Exception> Failures => _failures;

    /// <summary>
    /// Registers the guard on <paramref name="builder"/>, starts the host with <paramref name="start"/> and, unless
    /// <paramref name="allowFailure"/>, stops and disposes a host whose startup failed and throws
    /// <see cref="StartupDatabaseFailureException"/>.
    /// </summary>
    public IHost Start(IHostBuilder builder, Func<IHostBuilder, IHost> start, bool allowFailure = false)
    {
        builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(this);
            logging.AddFilter<StartupFailureGuard>(null, LogLevel.Trace);
        });
        var host = start(builder);
        if (allowFailure || !_failures.TryPeek(out var cause))
        {
            return host;
        }

        // Resource hygiene (docs/testing.md): the failed host is not left running until the class ends.
        try
        {
            host.StopAsync().GetAwaiter().GetResult();
        }
        finally
        {
            host.Dispose();
        }

        throw new StartupDatabaseFailureException(cause);
    }

    public ILogger CreateLogger(string categoryName) => new Listener(_failures);

    public void Dispose()
    {
    }

    private sealed class Listener(ConcurrentQueue<Exception> failures) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (exception is not null && string.Equals(eventId.Name, MigrationFailedEvent, StringComparison.Ordinal))
            {
                failures.Enqueue(exception);
            }
        }
    }
}

/// <summary>A test host's startup migration or demo seed failed; the original exception is the inner one.</summary>
public sealed class StartupDatabaseFailureException(Exception cause) : Exception(
    "Test host'u açılışta veritabanı hazırlığını tamamlayamadı (migration ya da demo tohumu): "
    + $"{cause.GetType().FullName}: {cause.Message}",
    cause);
