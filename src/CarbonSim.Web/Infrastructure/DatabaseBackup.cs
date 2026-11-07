using CarbonSim.Data;
using Microsoft.Data.Sqlite;

namespace CarbonSim.Web.Infrastructure;

/// <summary>
/// The administrator's own copy of the database (catalog <c>DownloadDatabase</c>, admin #25): taken
/// while the host is still writing, streamed as a file. <c>VACUUM INTO</c> is SQLite's online copy -
/// consistent even if a save is in flight - so the trainer never gets a half-written file, which a
/// plain file copy can.
/// </summary>
public static class DatabaseBackup
{
    /// <summary>
    /// Why a download cannot be had here, or null when it can. The copy is SQLite's own; a server
    /// database is not something to hand out as a file, so the page says so rather than failing.
    /// </summary>
    public static string? RefusalFor(string provider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);

        return string.Equals(provider, DatabaseProviders.Sqlite, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"The database download needs the SQLite store; this host runs on {provider}.";
    }

    /// <summary>
    /// Writes a consistent copy of the database beside the running host and hands back its path. The
    /// caller streams it and closes the stream, which deletes the copy.
    /// </summary>
    public static async Task<string> CopyAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        string folder = Path.Combine(Path.GetTempPath(), "carbonsim-downloads");
        Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, $"carbonsim-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.sqlite");

        await using SqliteConnection source = new(connectionString);
        await source.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using SqliteCommand command = source.CreateCommand();
        command.CommandText = "VACUUM INTO $target";
        command.Parameters.AddWithValue("$target", target);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);

        return target;
    }
}
