using System.Data.Common;
using CarbonSim.Web.Accounts;

namespace CarbonSim.Web.Admin;

/// <summary>One line the host logged, as the server page shows it.</summary>
/// <param name="At">When it was logged.</param>
/// <param name="Level">How serious it was.</param>
/// <param name="Category">Which part of the host wrote it.</param>
/// <param name="Text">The message with every configured secret masked; empty when withheld.</param>
/// <param name="Exception">The type of the exception it carried, if any; never the exception's own text.</param>
/// <param name="Withheld">Whether the message was kept out entirely because of what it carries.</param>
public sealed record RecentLogLine(
    DateTimeOffset At,
    LogLevel Level,
    string Category,
    string Text,
    string? Exception,
    bool Withheld);

/// <summary>
/// A logger provider that keeps the host's last few lines in memory for the server page. The copy is
/// for reading on a screen, so nothing that could carry a secret is kept: mail the host writes to its
/// log is withheld whole (that is how a password-reset code reaches a host with no mail transport),
/// configured secret values are masked wherever they appear, and an exception is named by its type
/// only, because exception text is where connection strings and message bodies turn up unasked.
/// The host's real log sinks are untouched; this decides only what the page can show.
/// </summary>
public sealed class RecentLog : ILoggerProvider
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

    private readonly int _capacity;
    private string[] _secrets;
    private readonly Queue<RecentLogLine> _lines = new();
    private readonly Lock _sync = new();
    private readonly TimeProvider _clock;

    public RecentLog(int capacity, IEnumerable<string> secrets, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        ArgumentNullException.ThrowIfNull(secrets);

        _capacity = capacity;
        _clock = clock ?? TimeProvider.System;

        _secrets = Ordered(secrets);
    }

    /// <summary>The kept lines, newest first.</summary>
    public IReadOnlyList<RecentLogLine> Lines
    {
        get
        {
            lock (_sync)
            {
                return [.. _lines.Reverse()];
            }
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
            // Unparseable: the whole string is already on the list.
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

        lock (_sync)
        {
            _secrets = Ordered([.. _secrets, secret]);
        }
    }

    public ILogger CreateLogger(string categoryName) => new Writer(this, categoryName);

    public void Dispose()
    {
    }

    private void Keep(LogLevel level, string category, string message, Exception? exception)
    {
        bool withheld = MailCategories.Contains(category);

        RecentLogLine line = new(
            _clock.GetUtcNow(),
            level,
            category,
            withheld ? string.Empty : Scrub(message),
            exception?.GetType().Name,
            withheld);

        lock (_sync)
        {
            _lines.Enqueue(line);

            while (_lines.Count > _capacity)
            {
                _lines.Dequeue();
            }
        }
    }

    // The longest first, so a connection string is masked whole before the password inside it.
    private static string[] Ordered(IEnumerable<string> secrets) =>
        [.. secrets
            .Where(secret => !string.IsNullOrWhiteSpace(secret))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(secret => secret.Length)];

    private string Scrub(string message)
    {
        string[] secrets;

        lock (_sync)
        {
            secrets = _secrets;
        }

        foreach (string secret in secrets)
        {
            message = message.Replace(secret, Mask, StringComparison.Ordinal);
        }

        return message;
    }

    private sealed class Writer(RecentLog log, string category) : ILogger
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

            // The formatter is given no exception, so its text cannot ride along in the message.
            log.Keep(logLevel, category, formatter(state, null), exception);
        }
    }
}
