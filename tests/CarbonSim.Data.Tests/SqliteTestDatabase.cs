using CarbonSim.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CarbonSim.Data.Tests;

/// <summary>
/// A throwaway SQLite database on disk with the schema the real migrations build, so the tests
/// exercise the same schema a deployment gets. The migrations run once per test process, into a
/// template every database is copied from. Disposing deletes the file.
/// </summary>
internal sealed class SqliteTestDatabase : IDisposable
{
    private static readonly Lazy<byte[]> Migrated = new(Migrate);

    private readonly string _path = NewPath();

    public SqliteTestDatabase()
    {
        File.WriteAllBytes(_path, Migrated.Value);
        Options = OptionsFor(_path);
    }

    public DbContextOptions<CarbonSimDbContext> Options { get; }

    /// <summary>A context on the same database file; callers dispose it.</summary>
    public CarbonSimDbContext CreateContext() => new(Options);

    public void Dispose() => Delete(_path);

    private static byte[] Migrate()
    {
        string path = NewPath();

        using (CarbonSimDbContext context = new(OptionsFor(path)))
        {
            context.Database.Migrate();
        }

        // Closing the last connection folds the write-ahead log back in, so the one file is all of it.
        ClearPool(path);
        byte[] migrated = File.ReadAllBytes(path);
        Delete(path);

        return migrated;
    }

    private static string NewPath() => Path.Combine(Path.GetTempPath(), $"carbonsim-test-{Guid.NewGuid():N}.sqlite");

    private static DbContextOptions<CarbonSimDbContext> OptionsFor(string path) =>
        new DbContextOptionsBuilder<CarbonSimDbContext>().UseSqlite($"Data Source={path}").Options;

    private static void Delete(string path)
    {
        ClearPool(path);
        File.Delete(path);
    }

    /// <summary>
    /// The pool keeps the file handle open on Windows, so it is cleared before the file is read or
    /// deleted: this file's pool only, because the test classes run beside each other.
    /// </summary>
    private static void ClearPool(string path)
    {
        using SqliteConnection pooled = new($"Data Source={path}");
        SqliteConnection.ClearPool(pooled);
    }
}
