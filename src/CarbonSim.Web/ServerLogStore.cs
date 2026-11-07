using Microsoft.Extensions.Logging;

namespace CarbonSim.Web;
/// <summary>
/// The recent log lines the server page shows. A bounded in-memory ring: the host already logs
/// everywhere else, and this is only the last few lines a trainer reads on the console.
/// </summary>
public sealed class ServerLogStore : ILoggerProvider
{
    private readonly object _gate = new();
    private readonly Queue<string> _lines = new();

    /// <summary>The lines kept, oldest first.</summary>
    public IReadOnlyList<string> Recent()
    {
        lock (_gate)
        {
            return [.. _lines];
        }
    }

    /// <summary>Keeps one line, dropping the oldest once the ring is full.</summary>
    public void Add(string line, int capacity = 200)
    {
        ArgumentNullException.ThrowIfNull(line);

        lock (_gate)
        {
            while (_lines.Count >= capacity)
            {
                _lines.Dequeue();
            }

            _lines.Enqueue(line);
        }
    }

    public ILogger CreateLogger(string categoryName) => new StoreLogger(this, categoryName);

    public void Dispose()
    {
    }

    private sealed class StoreLogger(ServerLogStore store, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            string message = formatter(state, exception);
            store.Add(string.Concat(DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"), " ", logLevel.ToString(), " ", category, ": ", message));
        }
    }
}
