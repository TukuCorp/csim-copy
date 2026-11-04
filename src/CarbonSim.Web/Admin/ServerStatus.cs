using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using CarbonSim.Data;
using CarbonSim.Web.Simulations;
using Microsoft.EntityFrameworkCore;

namespace CarbonSim.Web.Admin;

/// <summary>
/// What the console's server page shows: whether the host is healthy, which build it runs, how big
/// its database is and what it logged last. Built for display only, so it holds no setting a secret
/// lives in - not the connection string, not the registration PIN, not the bootstrap password.
/// </summary>
public sealed record ServerStatusView(
    bool DatabaseReachable,
    string Version,
    string Runtime,
    string OperatingSystem,
    string Environment,
    DateTimeOffset StartedAt,
    TimeSpan Uptime,
    string DatabaseProvider,
    long? DatabaseBytes,
    int RunsLoaded,
    IReadOnlyList<RecentLogLine> Log)
{
    /// <summary>Healthy while the database answers; the host can do nothing useful without it.</summary>
    public bool Healthy => DatabaseReachable;

    /// <summary>A size a person reads at a glance: bytes up to a kilobyte, then one decimal place.</summary>
    public static string Size(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes;
        int unit = 0;

        while (value >= 1024 && unit < units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0
            ? $"{bytes.ToString("N0", CultureInfo.CurrentCulture)} {units[0]}"
            : $"{value.ToString("N1", CultureInfo.CurrentCulture)} {units[unit]}";
    }
}

/// <summary>
/// Reads the server page's figures. It asks the console session first, so a caller who is not an
/// administrator gets nothing back however the page was reached.
/// </summary>
public sealed class ServerStatusReader
{
    private readonly IAdminSession _admin;
    private readonly IServiceScopeFactory _scopes;
    private readonly RecentLog _log;
    private readonly SimulationRegistry _runs;
    private readonly CarbonSimHostOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly TimeProvider _clock;
    private readonly ILogger<ServerStatusReader> _logger;

    public ServerStatusReader(
        IAdminSession admin,
        IServiceScopeFactory scopes,
        RecentLog log,
        SimulationRegistry runs,
        CarbonSimHostOptions options,
        IHostEnvironment environment,
        TimeProvider clock,
        ILogger<ServerStatusReader> logger)
    {
        _admin = admin ?? throw new ArgumentNullException(nameof(admin));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>The figures, or null for anyone but an administrator.</summary>
    public async Task<ServerStatusView?> ReadAsync(CancellationToken cancellationToken = default)
    {
        if (!await _admin.IsAdministratorAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        (bool reachable, long? bytes) = await DatabaseAsync(cancellationToken).ConfigureAwait(false);

        DateTimeOffset startedAt;
        using (Process process = Process.GetCurrentProcess())
        {
            startedAt = new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero);
        }

        DateTimeOffset now = _clock.GetUtcNow();

        return new ServerStatusView(
            reachable,
            BuildInfo.Version,
            RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription,
            _environment.EnvironmentName,
            startedAt,
            now > startedAt ? now - startedAt : TimeSpan.Zero,
            DatabaseProviders.IsPostgres(_options.Provider) ? DatabaseProviders.Postgres : DatabaseProviders.Sqlite,
            bytes,
            _runs.Ids.Count,
            _log.Lines);
    }

    /// <summary>
    /// Whether the database answers and how many bytes it holds, asked of the database itself
    /// rather than of a file path, so the page never needs to know where the data lives.
    /// </summary>
    private async Task<(bool Reachable, long? Bytes)> DatabaseAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopes.CreateScope();
        CarbonSimDbContext context = scope.ServiceProvider.GetRequiredService<CarbonSimDbContext>();

        bool reachable;

        try
        {
            reachable = await context.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbException exception)
        {
            _logger.LogWarning(exception, "The server page could not reach the database.");
            return (false, null);
        }

        if (!reachable)
        {
            return (false, null);
        }

        string sql = DatabaseProviders.IsPostgres(_options.Provider)
            ? "SELECT pg_database_size(current_database())"
            : "SELECT page_count * page_size FROM pragma_page_count(), pragma_page_size()";

        DbConnection connection = context.Database.GetDbConnection();

        try
        {
            await context.Database.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);

            await using DbCommand command = connection.CreateCommand();
            command.CommandText = sql;
            object? result = await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);

            return (true, result is null or DBNull ? null : Convert.ToInt64(result, CultureInfo.InvariantCulture));
        }
        catch (DbException exception)
        {
            _logger.LogWarning(exception, "The server page could not read the database size.");
            return (true, null);
        }
        finally
        {
            if (connection.State == ConnectionState.Open)
            {
                await context.Database.CloseConnectionAsync().ConfigureAwait(false);
            }
        }
    }
}
