using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Admin;

/// <summary>
/// What the administrator console asks of the host: the picture of the runs, and the controls
/// that drive one. Every control goes through the server-side driver, which takes the run's gate
/// and broadcasts what changed, so no screen ever mutates the engine itself. Every method is
/// refused unless the signed-in account holds the administrator role.
/// </summary>
public interface IAdminSession
{
    /// <summary>Whether the signed-in account may use the console at all.</summary>
    Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default);

    /// <summary>The runs on offer, the saved ones on the shelf, and one run in detail if named.</summary>
    Task<AdminSnapshot> SnapshotAsync(Guid? runId, CancellationToken cancellationToken = default);

    /// <summary>The same picture, with one trading system chosen for the report pages to scope to.</summary>
    Task<AdminSnapshot> SnapshotAsync(Guid? runId, int? systemId, CancellationToken cancellationToken = default);

    /// <summary>The configured scenario as an editable draft, or null for a caller who is not an administrator.</summary>
    Task<ScenarioDraft?> SetupDraftAsync(CancellationToken cancellationToken = default);

    /// <summary>Builds a pending run from an edited draft and saves it; throws with every problem at once.</summary>
    Task<Guid> CreateRunAsync(ScenarioDraft draft, CancellationToken cancellationToken = default);

    /// <summary>Loads a saved run back onto the shelf.</summary>
    Task LoadRunAsync(Guid simulationId, CancellationToken cancellationToken = default);

    /// <summary>Takes a run off the shelf and deletes its saved copy.</summary>
    Task DeleteRunAsync(Guid simulationId, CancellationToken cancellationToken = default);

    /// <summary>Starts a pending run's first year, or opens the next year of a closed one.</summary>
    Task BeginYearAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task PauseAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task ResumeAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task HaltAsync(Guid simulationId, TimeSpan? warnLead, CancellationToken cancellationToken = default);

    Task EndYearAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task EndSimulationAsync(Guid simulationId, CancellationToken cancellationToken = default);

    /// <summary>Changes the rules a live run trades under: the price collar, mid-run.</summary>
    Task ChangeRulesAsync(Guid simulationId, decimal? floor, decimal? ceiling, CancellationToken cancellationToken = default);

    Task SetMessagingAsync(Guid simulationId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Opens or closes the exchange, the OTC market or the leaderboard mid-run; null leaves one as it is.</summary>
    /// <summary>The end-of-year system modifications: offset usage limit, banking limit and cash penalty; null leaves one as it is.</summary>
    Task ChangeComplianceRulesAsync(Guid simulationId, decimal? offsetUsageLimit, decimal? bankingLimit, decimal? penaltyPerTonne, CancellationToken cancellationToken = default);

    /// <summary>The end-of-year modifications for the years not yet granted: cap, reduction, free share, growth, offset supply.</summary>
    Task ChangeFutureYearsAsync(Guid simulationId, FutureYearChange change, CancellationToken cancellationToken = default);

    /// <summary>Moves a stopped clock to another point of the live year.</summary>
    Task SetClockAsync(Guid simulationId, TimeSpan elapsed, CancellationToken cancellationToken = default);

    /// <summary>Calls off a pause after an auction that would resume itself.</summary>
    Task CancelAutoResumeAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task SetMarketAccessAsync(Guid simulationId, bool? exchange, bool? otc, bool? leaderboard, CancellationToken cancellationToken = default);

    /// <summary>Posts the trainer's line to the room, or to one company when one is named.</summary>
    Task AnnounceAsync(Guid simulationId, string text, string? toCompany, CancellationToken cancellationToken = default);

    Task IssueFineAsync(Guid simulationId, int unitId, decimal amount, string description, CancellationToken cancellationToken = default);

    Task DisburseOffsetsAsync(Guid simulationId, int companyId, decimal volume, int? fromSystemId = null, CancellationToken cancellationToken = default);

    Task AddAbatementAsync(Guid simulationId, int unitId, int optionIndex, CancellationToken cancellationToken = default);

    /// <summary>Adds a project to a sector's menu, or changes the one with its code, for what is bought from now on.</summary>
    Task SetAbatementOptionAsync(Guid simulationId, string sector, AbatementMenu option, CancellationToken cancellationToken = default);

    Task ApplyShockAsync(Guid simulationId, int unitId, int year, decimal deltaTonnes, CancellationToken cancellationToken = default);

    Task SetAutoTradeAsync(Guid simulationId, int unitId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Opens or closes registration and sets the access PIN visitors must quote.</summary>
    Task SetRegistrationAsync(bool open, string pin, CancellationToken cancellationToken = default);

    /// <summary>One report as CSV, or null for a caller who may not read it or a report that does not exist.</summary>
    Task<string?> CsvAsync(Guid simulationId, string report, CancellationToken cancellationToken = default);
    /// <summary>The host health, version, database size, recent logs and run counts, or null for a caller who is not an administrator.</summary>
    Task<ServerStatusView?> ServerStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>The currencies an exercise may be set to, with the ones a run already plays in, or null for a caller who is not an administrator.</summary>
    Task<IReadOnlyList<AdminCurrencyView>?> CurrenciesAsync(CancellationToken cancellationToken = default);

    /// <summary>Adds a currency the setup may then offer.</summary>
    Task AddCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default);

    /// <summary>Changes the sign or decimals of a currency already on the list.</summary>
    Task UpdateCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default);

    /// <summary>Takes a currency off the list; refused while a saved or live run plays in it.</summary>
    Task RemoveCurrencyAsync(string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every saved exercise from the database (admin #25). The word must be RESET,
    /// case-sensitive; a backup is taken first and its file name comes back in the result.
    /// Refused while any live exercise is on the shelf, so a run in memory never outlives its save.
    /// </summary>
    Task<ResetDatabaseResult> ResetDatabaseAsync(string confirmWord, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops the host (admin #25). The word must be RESTART, case-sensitive; the caller defers
    /// the stop until after its response is sent. Refused for anyone but an administrator.
    /// </summary>
    Task RequestRestartAsync(string confirmWord, IHostApplicationLifetime lifetime, CancellationToken cancellationToken = default);
}
