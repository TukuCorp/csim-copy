using CarbonSim.Data;
using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Snapshot;
using Microsoft.EntityFrameworkCore;

namespace CarbonSim.Data.Tests;

/// <summary>
/// A throwaway SQLite database on disk, created by running the real migrations, so the tests
/// exercise the same schema a deployment gets. Disposing deletes the file.
/// </summary>
internal sealed class SqliteTestDatabase : IDisposable
{
    private readonly string _path;

    public SqliteTestDatabase()
    {
        _path = Path.Combine(Path.GetTempPath(), $"carbonsim-test-{Guid.NewGuid():N}.sqlite");
        Options = new DbContextOptionsBuilder<CarbonSimDbContext>()
            .UseSqlite($"Data Source={_path}")
            .Options;

        using CarbonSimDbContext context = CreateContext();
        context.Database.Migrate();
    }

    public DbContextOptions<CarbonSimDbContext> Options { get; }

    /// <summary>A context on the same database file; callers dispose it.</summary>
    public CarbonSimDbContext CreateContext() => new(Options);

    /// <summary>Saves a run and reads it back through a second context, as a restarted host would.</summary>
    public async Task<SimulationSnapshot> SaveAndLoadAsync(SimulationSnapshot snapshot)
    {
        using (CarbonSimDbContext context = CreateContext())
        {
            await new EfSimulationRepository(context).SaveAsync(snapshot);
        }

        using (CarbonSimDbContext context = CreateContext())
        {
            SimulationSnapshot? loaded = await new EfSimulationRepository(context).LoadAsync(snapshot.Id);

            return loaded ?? throw new InvalidOperationException("The saved run did not load back.");
        }
    }

    public void Dispose()
    {
        // The pools keep the file handle open on Windows, so clear them before deleting.
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();

        if (File.Exists(_path))
        {
            File.Delete(_path);
        }
    }
}
