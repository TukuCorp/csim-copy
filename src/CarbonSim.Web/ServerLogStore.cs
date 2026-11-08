using System.Data.Common;
using CarbonSim.Web.Accounts;
using Microsoft.Extensions.Logging;

namespace CarbonSim.Web;

/// <summary>
/// The recent log lines the server page shows. A bounded in-memory ring: the host already logs
/// everywhere else, and this is only the last few lines a trainer reads on the console. The copy
/// is for reading on a screen, so nothing that could carry a secret is kept: mail the host writes
/// to its log is withheld whole (that is how a password-reset code reaches a host with no mail
/// transport), configured secret values are masked wherever they appear, and an exception is named
/// by its type only, because exception text is where connection strings and message bodies turn up
/// unasked. The host's real log sinks are untouched; this decides only what the page can show.
/// </summary>
public sealed class ServerLogStore : ILoggerProvider
{
    /// <summary>What a masked secret reads as.</summary>
    public const string Mask = "[withheld]";

    /// <summary>
    /// The categories whose messages are mail. The logging sender writes the whole message, reset
    /// code included, and a code is a one-time password: it has no place on any screen.
    /// </summary>
    private static readonly HashSet<string> MailCategories = new(StringComparer.Ordinal)
    {
        typeof(LoggingEmailSender).FullName!,
    };

    private readonly object _gate = new();
    private readonly Queue<string> _lines = new();
    private readonly int _capacity;
    private string[] _secrets;

    public ServerLogStore(int capacity = 200, IEnumerable<string>? secrets = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);

        _capacity = capacity;
        _secrets = Ordered(secrets ?? []);
    }

    /// <summary>The lines kept, oldest first.</summary>
    public IReadOnlyList<string> Recent()
    {
        lock (_gate)
        {
            return [.. _lines];
        }
    }

    /// <summary>
    /// The values a connection string must never show: the whole string, and any password in it.
    /// A string that does not parse is still masked whole.
    /// </summary>
    public static IEnumerable<string> SecretsOf(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return [];
        }

        List<string> secrets = [connectionString];

        try
        {
            DbConnectionStringBuilder parsed = new() { ConnectionString = connectionString };

            foreach (string key in new[] { "password", "pwd" })
            {
                if (parsed.TryGetValue(key, out object? value) && value?.ToString() is { Length: > 0 } password)
                {
                    secrets.Add(password);
                }
            }
        }
        catch (ArgumentException)
        {
            /// Unparseable: the whole string is already on the list.
        }

        return secrets;
    }

    /// <summary>
    /// Masks a secret the host learns while it runs - a registration PIN the administrator sets
    /// from the console, say - from every line kept after this. Earlier secrets stay masked.
    /// </summary>
    public void AddSecret(string secret)
    {
        if (string.IsNullOrWhiteSpace(secret))
        {
            return;
        }

        lock (_gate)
        {
            _secrets = Ordered([.. _secrets, secret]);
        }
    }

    public ILogger CreateLogger(string categoryName) => new StoreLogger(this, categoryName);

    public void Dispose()
    {
    }

    private void Keep(LogLevel level, string category, string message, Exception? exception)
    {
        /// Assumption: withheld means the line is never stored, which keeps main page and view unchanged.
        if (MailCategories.Contains(category))
        {
            return;
        }

        string line = string.Concat(
            DateTimeOffset.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
            " ",
            level.ToString(),
            " ",
            category,
            ": ",
            Scrub(message));

        if (exception is not null)
        {
            line += " (" + exception.GetType().Name + ")";
        }

        lock (_gate)
        {
            while (_lines.Count >= _capacity)
            {
                _lines.Dequeue();
            }

            _lines.Enqueue(line);
        }
    }

    /// The longest first, so a connection string is masked whole before the password inside it.
    private static string[] Ordered(IEnumerable<string> secrets) =>
        [.. secrets
            .Where(secret => !string.IsNullOrWhiteSpace(secret))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(secret => secret.Length)];

    private string Scrub(string message)
    {
        string[] secrets;

        lock (_gate)
        {
            secrets = _secrets;
        }

        foreach (string secret in secrets)
        {
            message = message.Replace(secret, Mask, StringComparison.Ordinal);
        }

        return message;
    }

    private sealed class StoreLogger(ServerLogStore store, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel is >= LogLevel.Information and < LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);

            if (!IsEnabled(logLevel))
            {
                return;
            }

            /// The formatter is given no exception, so its text cannot ride along in the message.
            store.Keep(logLevel, category, formatter(state, null), exception);
        }
    }
}
