using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace TalepYonetim.IntegrationTests;

/// <summary>
/// Collects every log line the host writes — every category, every level, the exception included —
/// so a test can prove what never reaches the logs (docs/security.md, Logging).
/// </summary>
public sealed class LogCapture : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _lines = new();

    public IReadOnlyCollection<string> Lines => _lines;

    /// <summary>Registers the capture on the host, at the lowest level, whatever the configuration filters.</summary>
    public void AddTo(IServiceCollection services) =>
        services.AddLogging(logging =>
        {
            logging.AddProvider(this);
            logging.AddFilter<LogCapture>(null, LogLevel.Trace);
        });

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _lines);

    public void Dispose()
    {
    }

    private sealed class Logger(string category, ConcurrentQueue<string> lines) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            lines.Enqueue($"{logLevel} {category}: {formatter(state, exception)} {exception}");
    }
}
