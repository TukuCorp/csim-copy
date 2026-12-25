using System.Security.Claims;
using CarbonSim.Data;
using CarbonSim.Data.Accounts;
using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
using CarbonSim.Web.Currency;
using CarbonSim.Web.Infrastructure;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Admin;

/// <summary>
/// The console's read model and its front door. A screen asks for one <see cref="AdminSnapshot"/>,
/// which is built inside each run's gate from plain records, and every control is forwarded to the
/// driver, which is the only thing that touches the engine. The account's role is checked here on
/// every call, so a player who reaches a console screen gets a refusal rather than a run's data.
/// </summary>
public sealed class AdminSession : IAdminSession
{
    private readonly SimulationRegistry _runs;
    private readonly SimulationClockService _driver;
    private readonly IServiceScopeFactory _scopes;
    private readonly AuthenticationStateProvider _authentication;
    private readonly RegistrationPolicy _registration;
    private readonly CarbonSimHostOptions _options;
    private readonly IHostEnvironment _environment;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    private readonly ServerLogStore? _logs;
    private readonly ExerciseCurrencyCatalog _currencies;

    public AdminSession(
        SimulationRegistry runs,
        SimulationClockService driver,
        IServiceScopeFactory scopes,
        AuthenticationStateProvider authentication,
        RegistrationPolicy registration,
        CarbonSimHostOptions options,
        IHostEnvironment environment,
        IHttpContextAccessor? httpContextAccessor = null,
        ServerLogStore? logs = null,
        ExerciseCurrencyCatalog? currencies = null)
    {
        _runs = runs ?? throw new ArgumentNullException(nameof(runs));
        _driver = driver ?? throw new ArgumentNullException(nameof(driver));
        _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
        _authentication = authentication ?? throw new ArgumentNullException(nameof(authentication));
        _registration = registration ?? throw new ArgumentNullException(nameof(registration));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
        _httpContextAccessor = httpContextAccessor;
        _logs = logs;
        _currencies = currencies ?? new ExerciseCurrencyCatalog(environment, options);
    }

    public async Task<bool> IsAdministratorAsync(CancellationToken cancellationToken = default)
    {
        ClaimsPrincipal user = await CurrentUserAsync().ConfigureAwait(false);

        return user.IsInRole(nameof(AccountRole.Administrator));
    }

    public async Task<AdminSnapshot> SnapshotAsync(Guid? runId, CancellationToken cancellationToken = default)
        => await SnapshotAsync(runId, null, cancellationToken).ConfigureAwait(false);

    /// <summary>The console picture, with one trading system chosen as the one the report pages scope to.</summary>
    public async Task<AdminSnapshot> SnapshotAsync(Guid? runId, int? systemId, CancellationToken cancellationToken = default)
    {
        ClaimsPrincipal user = await CurrentUserAsync().ConfigureAwait(false);

        if (!user.IsInRole(nameof(AccountRole.Administrator)))
        {
            return AdminSnapshot.Denied(user.Identity?.Name);
        }

        List<AdminRunSummary> runs = [];

        foreach (Guid id in _runs.Ids)
        {
            if (_runs.Contains(id))
            {
                runs.Add(await _runs.ReadAsync(id, Summarise).ConfigureAwait(false));
            }
        }

        List<AdminSavedRun> saved = [];

        using (IServiceScope scope = _scopes.CreateScope())
        {
            ISimulationRepository store = scope.ServiceProvider.GetRequiredService<ISimulationRepository>();

            foreach (SimulationSummary summary in await store.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                saved.Add(new AdminSavedRun(
                    summary.Id,
                    summary.Name,
                    summary.State.ToString(),
                    summary.CurrentYear,
                    _runs.Contains(summary.Id)));
            }
        }

        Guid? selected = runId is { } candidate && _runs.Contains(candidate) ? candidate : null;
        AdminRunDetail? detail = selected is { } selectedId
            ? await DetailAsync(selectedId, systemId, cancellationToken).ConfigureAwait(false)
            : null;

        return new AdminSnapshot(
            true,
            user.Identity?.Name,
            null,
            null,
            runs,
            saved,
            selected,
            detail,
            new AdminRegistrationView(_registration.Open, _registration.Pin));
    }

    public async Task<ScenarioDraft?> SetupDraftAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        string path = _options.ScenarioPath(_environment);

        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"The configured scenario '{path}' does not exist.");
        }

        ScenarioDraft draft = ScenarioDraft.Parse(await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false));

        // A run's identity comes from its seed, so a draft that seeded a run already under way
        // would build a second exercise over the first. The form opens on a seed that is free.
        HashSet<ulong> inUse = [.. _runs.Ids.Select(id => _runs.Run(id).Simulation.Seed)];

        while (draft.Seed is { } seed && inUse.Contains(seed))
        {
            draft.Seed = seed + 1;
        }

        return draft;
    }

    public async Task<Guid> CreateRunAsync(ScenarioDraft draft, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(draft);

        await RequireAdministratorAsync().ConfigureAwait(false);

        return await _driver.CreateRunAsync(draft.ToJson(), "administrator-setup", cancellationToken).ConfigureAwait(false);
    }

    public async Task LoadRunAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.LoadRunAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteRunAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.DeleteRunAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task BeginYearAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);

        SimulationState state = await _runs.ReadAsync(simulationId, run => run.Simulation.State).ConfigureAwait(false);

        switch (state)
        {
            case SimulationState.Pending:
                await _driver.StartAsync(simulationId, cancellationToken).ConfigureAwait(false);
                break;

            case SimulationState.YearEnded:
                await _driver.BeginNextYearAsync(simulationId, cancellationToken).ConfigureAwait(false);
                break;

            default:
                throw new InvalidOperationException(
                    $"A simulation that is {state} cannot begin a year; pause, halt or end the year first.");
        }
    }

    public async Task PauseAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.PauseAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task ResumeAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.ResumeAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task HaltAsync(Guid simulationId, TimeSpan? warnLead, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.RequestHaltAsync(simulationId, warnLead, cancellationToken).ConfigureAwait(false);
    }

    public async Task EndYearAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.EndYearAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task EndSimulationAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.EndSimulationAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task ChangeRulesAsync(
        Guid simulationId,
        decimal? floor,
        decimal? ceiling,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);

        ClaimsPrincipal user = await CurrentUserAsync().ConfigureAwait(false);

        await _driver
            .ChangeRulesAsync(simulationId, floor, ceiling, user.Identity?.Name ?? "trainer", cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task SetMessagingAsync(Guid simulationId, bool enabled, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.SetMessagingAsync(simulationId, enabled, cancellationToken).ConfigureAwait(false);
    }

    public async Task ChangeComplianceRulesAsync(
        Guid simulationId,
        decimal? offsetUsageLimit,
        decimal? bankingLimit,
        decimal? penaltyPerTonne,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver
            .ChangeComplianceRulesAsync(simulationId, offsetUsageLimit, bankingLimit, penaltyPerTonne, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task ChangeFutureYearsAsync(Guid simulationId, FutureYearChange change, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.ChangeFutureYearsAsync(simulationId, change, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetClockAsync(Guid simulationId, TimeSpan elapsed, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.SetClockAsync(simulationId, elapsed, cancellationToken).ConfigureAwait(false);
    }

    public async Task CancelAutoResumeAsync(Guid simulationId, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.CancelAutoResumeAsync(simulationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetMarketAccessAsync(
        Guid simulationId,
        bool? exchange,
        bool? otc,
        bool? leaderboard,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.SetMarketAccessAsync(simulationId, exchange, otc, leaderboard, cancellationToken).ConfigureAwait(false);
    }

    public async Task AnnounceAsync(Guid simulationId, string text, string? toCompany, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.AnnounceAsync(simulationId, text, toCompany, cancellationToken).ConfigureAwait(false);
    }

    public async Task IssueFineAsync(
        Guid simulationId,
        int unitId,
        decimal amount,
        string description,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.IssueFineAsync(simulationId, unitId, amount, description, cancellationToken).ConfigureAwait(false);
    }

    public async Task DisburseOffsetsAsync(
        Guid simulationId,
        int companyId,
        decimal volume,
        int? fromSystemId = null,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.DisburseOffsetsAsync(simulationId, companyId, volume, fromSystemId, cancellationToken).ConfigureAwait(false);
    }

    public async Task AddAbatementAsync(
        Guid simulationId,
        int unitId,
        int optionIndex,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.AddAbatementAsync(simulationId, unitId, optionIndex, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetAbatementOptionAsync(
        Guid simulationId,
        string sector,
        AbatementMenu option,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.SetAbatementOptionAsync(simulationId, sector, option, cancellationToken).ConfigureAwait(false);
    }

    public async Task ApplyShockAsync(
        Guid simulationId,
        int unitId,
        int year,
        decimal deltaTonnes,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.ApplyShockAsync(simulationId, unitId, year, deltaTonnes, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetAutoTradeAsync(
        Guid simulationId,
        int unitId,
        bool enabled,
        CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _driver.SetAutoTradeAsync(simulationId, unitId, enabled, cancellationToken).ConfigureAwait(false);
    }

    public async Task SetRegistrationAsync(bool open, string pin, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);

        _registration.SetOpen(open);
        _registration.SetPin(pin);
    }

    public async Task<string?> CsvAsync(Guid simulationId, string report, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(cancellationToken).ConfigureAwait(false)
            || !AdminReport.IsKnown(report)
            || !_runs.Contains(simulationId))
        {
            return null;
        }

        AdminRunDetail detail = await DetailAsync(simulationId, null, cancellationToken).ConfigureAwait(false);

        return AdminCsv.For(report, detail);
    }

    /// <summary>
    /// The host own health for the server page: the build, the database file where there is
    /// one, the runs on the shelf and in the store, and the recent log lines. Listing the store
    /// proves the database answers, so a database the host cannot reach reads as unhealthy.
    /// </summary>
    public async Task<ServerStatusView?> ServerStatusAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        int saved = 0;
        bool healthy = true;

        try
        {
            using IServiceScope scope = _scopes.CreateScope();

            saved = (await scope.ServiceProvider
                .GetRequiredService<ISimulationRepository>()
                .ListAsync(cancellationToken)
                .ConfigureAwait(false)).Count;
        }
        catch (Exception)
        {
            healthy = false;
        }

        return new ServerStatusView(
            healthy,
            BuildInfo.Version,
            _options.Provider,
            DatabaseSizeBytes(_options),
            _runs.Ids.Count,
            saved,
            _logs?.Recent() ?? [],
            DateTimeOffset.UtcNow);
    }

    /// <summary>
    /// The currencies the setup may play an exercise in, with the ones a run already uses marked: a
    /// currency in use is the one thing the console refuses to remove (admin #38).
    /// </summary>
    public async Task<IReadOnlyList<AdminCurrencyView>?> CurrenciesAsync(CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        IReadOnlySet<string> inUse = await CurrenciesInUseAsync(cancellationToken).ConfigureAwait(false);

        return
        [
            .. _currencies.Entries().Select(entry => new AdminCurrencyView(
                entry.Code,
                entry.Symbol,
                entry.Decimals,
                inUse.Contains(entry.Code))),
        ];
    }

    public async Task AddCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _currencies.AddAsync(code, symbol, decimals).ConfigureAwait(false);
    }

    public async Task UpdateCurrencyAsync(string code, string symbol, int decimals, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);
        await _currencies.UpdateAsync(code, symbol, decimals).ConfigureAwait(false);
    }

    public async Task RemoveCurrencyAsync(string code, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);

        IReadOnlySet<string> inUse = await CurrenciesInUseAsync(cancellationToken).ConfigureAwait(false);

        await _currencies.RemoveAsync(code, [.. inUse]).ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes every saved exercise, keeping a consistent backup first (admin #25). The backup is
    /// SQLite's own online copy, so a save in flight cannot tear it; the reset is refused while a
    /// live exercise is on the shelf, so a run in memory never outlives its save.
    /// </summary>
    public async Task<ResetDatabaseResult> ResetDatabaseAsync(string confirmWord, CancellationToken cancellationToken = default)
    {
        await RequireAdministratorAsync().ConfigureAwait(false);

        if (!string.Equals(confirmWord, "RESET", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Type RESET to confirm the database reset.");
        }

        if (DatabaseBackup.RefusalFor(_options.Provider) is { } refusal)
        {
            throw new InvalidOperationException(refusal);
        }

        int live = _runs.Ids.Count;

        if (live > 0)
        {
            throw new AdminBusyException(live, $"The database cannot be reset while {live} live exercises are on the shelf; unload them first.");
        }

        string folder = Path.Combine(_environment.ContentRootPath, "App_Data", "backups");
        string path = await DatabaseBackup.CopyToFolderAsync(_options.ConnectionString, folder, "carbonsim-backup", cancellationToken).ConfigureAwait(false);

        int deleted = 0;

        using (IServiceScope scope = _scopes.CreateScope())
        {
            ISimulationRepository store = scope.ServiceProvider.GetRequiredService<ISimulationRepository>();

            foreach (SimulationSummary summary in await store.ListAsync(cancellationToken).ConfigureAwait(false))
            {
                if (await store.DeleteAsync(summary.Id, cancellationToken).ConfigureAwait(false))
                {
                    deleted++;
                }
            }
        }

        return new ResetDatabaseResult(Path.GetFileName(path), path, deleted);
    }

    /// <summary>
    /// Stops the host (admin #25). The caller passes the lifetime whose StopApplication runs after
    /// its response is sent, so the administrator reads the acknowledgement, not a dropped connection.
    /// </summary>
    public async Task RequestRestartAsync(string confirmWord, IHostApplicationLifetime lifetime, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(lifetime);
        await RequireAdministratorAsync().ConfigureAwait(false);

        if (!string.Equals(confirmWord, "RESTART", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Type RESTART to confirm the server restart.");
        }

        lifetime.StopApplication();
    }

    /// <summary>Every currency a live run or a saved run is played in.</summary>
    private async Task<IReadOnlySet<string>> CurrenciesInUseAsync(CancellationToken cancellationToken)
    {
        HashSet<string> inUse = new(StringComparer.OrdinalIgnoreCase);

        foreach (Guid id in _runs.Ids)
        {
            if (_runs.Contains(id))
            {
                inUse.Add(await _runs.ReadAsync(id, run => run.Simulation.Rules.CurrencyCode).ConfigureAwait(false));
            }
        }

        using IServiceScope scope = _scopes.CreateScope();
        ISimulationRepository store = scope.ServiceProvider.GetRequiredService<ISimulationRepository>();

        foreach (SimulationSummary summary in await store.ListAsync(cancellationToken).ConfigureAwait(false))
        {
            inUse.Add(summary.CurrencyCode);
        }

        return inUse;
    }

    internal static long? DatabaseSizeBytes(CarbonSimHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (!DatabaseProviders.IsKnown(options.Provider) || !string.Equals(options.Provider, DatabaseProviders.Sqlite, StringComparison.Ordinal))
        {
            return null;
        }

        string path = options.ConnectionString.Trim();

        const string prefix = "Data Source=";

        if (path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            path = path.Trim()[prefix.Length..].Trim();
        }

        return File.Exists(path) ? new FileInfo(path).Length : null;
    }

    /// <summary>The run's detail with each human company's player named as their account is shown.</summary>
    private async Task<AdminRunDetail> DetailAsync(Guid simulationId, int? systemId, CancellationToken cancellationToken)
    {
        AdminRunDetail detail = await _runs
            .ReadAsync(
                simulationId,
                run => BuildDetail(run, Choose(run, systemId)))
            .ConfigureAwait(false);
        IReadOnlyDictionary<string, string> players = await PlayersAsync(cancellationToken).ConfigureAwait(false);

        return detail with
        {
            Leaderboard =
            [
                .. detail.Leaderboard.Select(row => players.TryGetValue(row.Company, out string? player) ? row with { Player = player } : row),
            ],
        };
    }

    /// <summary>The chosen system, or the run's first when none is named or the name is not one of its own.</summary>
    private static TradingSystemScope Choose(HostedRun run, int? systemId) =>
        run.Simulation.Scopes.FirstOrDefault(scope => scope.TradingSystem.Id == systemId) ?? run.Simulation.Scopes[0];

    private async Task<IReadOnlyDictionary<string, string>> PlayersAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = _scopes.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AccountCompanyResolver>()
            .PlayersByCompanyAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<ClaimsPrincipal> CurrentUserAsync()
    {
        // An HTTP request - a CSV export, say - has its own principal, and asking the circuit's
        // authentication provider outside a circuit throws. A live Blazor circuit is the reverse:
        // the request that opened it is long gone, so the provider is the only source.
        if (_httpContextAccessor?.HttpContext is { User.Identity.IsAuthenticated: true } context)
        {
            return context.User;
        }

        try
        {
            AuthenticationState state = await _authentication.GetAuthenticationStateAsync().ConfigureAwait(false);

            return state.User;
        }
        catch (InvalidOperationException)
        {
            return new ClaimsPrincipal(new ClaimsIdentity());
        }
    }

    private async Task RequireAdministratorAsync()
    {
        if (!await IsAdministratorAsync().ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Only an administrator may drive a simulation.");
        }
    }

    private static AdminRunSummary Summarise(HostedRun run)
    {
        Simulation simulation = run.Simulation;
        Parameters parameters = simulation.ClockRules;

        return new AdminRunSummary(
            simulation.Id,
            simulation.Name,
            simulation.State.ToString(),
            RunViews.YearOf(simulation),
            parameters.Years,
            simulation.Companies.Count,
            simulation.Companies.Count(company => company.Owner.Kind == PlayerKind.Human),
            simulation.Units.Count,
            run.MessagingEnabled);
    }

    private static AdminRunDetail BuildDetail(HostedRun run, TradingSystemScope books)
    {
        Simulation simulation = run.Simulation;
        Parameters parameters = books.Rules;
        int year = RunViews.YearOf(simulation);
        Standing standing = new(simulation);

        List<AdminSectorView> sectors =
        [
            .. books.Sectors.Select(sector => new AdminSectorView(
                sector.Name,
                sector.EmissionShare,
                books.Units.Count(unit => string.Equals(unit.Sector.Name, sector.Name, StringComparison.Ordinal)),
                books.Units
                    .Where(unit => string.Equals(unit.Sector.Name, sector.Name, StringComparison.Ordinal))
                    .Sum(unit => books.Allocation.FreeAllocationFor(unit, year)))
            {
                AbatementMenu = [.. sector.AbatementMenu],
                IntensityBenchmark = sector.IntensityBenchmark,
                AiShare = sector.AiShare,
                AiDifficulty = sector.AiDifficulty?.ToString(),
            }),
        ];

        List<AdminCompanyView> companies = [];

        foreach (Company company in books.Companies)
        {
            CompanyScore score = Scoring.ForYear(books, company, year);
            CompanyCompliance? result = books.Compliance.For(company, year);
            decimal emissions = standing.Emissions(company, year);
            decimal free = books.Allocation.FreeAllocationFor(company, year);

            companies.Add(new AdminCompanyView(
                company.Id,
                company.Name,
                company.Sector.Name,
                company.Owner.Name,
                company.Owner.Kind == PlayerKind.Ai,
                company.Capital,
                emissions,
                result?.Obligation ?? emissions,
                free,
                result?.Shortfall ?? standing.Shortfall(company, year),
                score.CostOfCompliance,
                score.MarginalCostOfCompliance,
                Scoring.FinalLongShortPosition(books, company),
                result is not null,
                result?.PenaltyCash ?? 0m));
        }

        List<AdminUnitView> units = [];

        foreach (Unit unit in books.Units)
        {
            List<AdminAbatementOptionView> opportunities = [];

            for (int index = 0; index < unit.AbatementOptions.Count; index++)
            {
                AbatementOption option = unit.AbatementOptions[index];

                opportunities.Add(new AdminAbatementOptionView(
                    index,
                    option.Code,
                    option.Name,
                    option.AnnualReduction,
                    option.UpfrontCost,
                    option.ImplementationYears,
                    option.LifetimeYears,
                    option.AnnualNetRevenue,
                    !books.Abatements.CanImplement(unit, option, simulation.CurrentYear)));
            }

            units.Add(new AdminUnitView(
                unit.Id,
                unit.Name,
                unit.Company.Name,
                unit.Sector.Name,
                unit.BaselineEmissions,
                books.Allocation.FreeAllocationFor(unit, year),
                standing.Emissions(unit, year),
                books.Abatements.ReductionsFor(unit, year),
                unit.Company.Owner.Kind == PlayerKind.Ai,
                unit.AutoTrade,
                books.Abatements.IsShutDown(unit, year),
                books.Abatements.For(unit).Count,
                unit.Company.Id,
                opportunities)
            {
                AnnualOutput = unit.AnnualOutput,
                AllowanceAllotted = simulation.Allocation.Years.Sum(vintage => simulation.Allotments.Allotted(unit, Product.Allowance(vintage))),
                OffsetAllotted = simulation.Allotments.Allotted(unit, Product.Offset),
            });
        }

        List<AdminLeaderView> leaderboard = LeaderRows(Leaderboard.Rank(books));
        List<AdminLeaderYearView> leaderboardYears = simulation.CurrentYear >= 1
            ? [.. Enumerable.Range(1, year).Select(each => new AdminLeaderYearView(each, LeaderRows(Leaderboard.RankYear(books, each))))]
            : [];

        List<AdminPriceView> prices = [];

        foreach (int tradeYear in books.Allocation.Years)
        {
            List<MarketTrade> auctions =
            [
                .. books.Journal.In(tradeYear, TradeChannel.Auction).Where(trade => trade.Price > 0m),
            ];

            prices.Add(new AdminPriceView(
                tradeYear,
                books.Journal.Volume(tradeYear, tradeYear, kind: ProductKind.Allowance),
                books.Journal.AveragePrice(tradeYear, tradeYear, kind: ProductKind.Allowance),
                books.Journal.Volume(tradeYear, tradeYear, kind: ProductKind.Offset),
                books.Journal.AveragePrice(tradeYear, tradeYear, kind: ProductKind.Offset),
                auctions.Count == 0 ? null : auctions.Sum(trade => trade.Consideration) / auctions.Sum(trade => trade.Volume),
                auctions.Count == 0 ? null : auctions.Min(trade => trade.Price),
                auctions.Count == 0 ? null : auctions.Max(trade => trade.Price),
                books.Journal.In(tradeYear).Count()));
        }

        List<AdminSurrenderView> surrender = [];

        foreach (Company company in books.Companies)
        {
            CompanyCompliance? result = books.Compliance.For(company, year);
            decimal emissions = standing.Emissions(company, year);
            decimal free = books.Allocation.FreeAllocationFor(company, year);
            // A live year reads the engine's surrender plan, so under manual surrender the trainer sees
            // what the company has actually set rather than everything it could surrender.
            SurrenderPlan? plan = result is null ? books.Compliance.Plan(company, year) : null;
            decimal shortfall = result?.Shortfall ?? plan!.Shortfall;
            decimal covered = result?.Covered ?? plan!.Offsets + plan.Allowances;

            surrender.Add(new AdminSurrenderView(
                company.Id,
                company.Name,
                string.Join(", ", company.Units.Select(unit => unit.Name)),
                emissions,
                result?.Obligation ?? emissions,
                covered,
                result?.AllowancesSurrendered ?? 0m,
                result?.OffsetsSurrendered ?? 0m,
                result?.Banked ?? 0m,
                result?.Forfeited ?? 0m,
                shortfall,
                result?.PenaltyCash ?? 0m,
                result is not null)
            {
                HasSetSurrender = books.Rules.AutomaticSurrender || company.Owner.Kind != PlayerKind.Human
                    ? null
                    : books.Compliance.InstructionFor(company, year) is not null,
            });
        }

        SystemReport report = SystemReport.For(books, year);
        // Nothing is left to count down once the year has been closed or the simulation has ended.
        bool yearOver = simulation.State is SimulationState.YearEnded or SimulationState.GameEnded;

        List<HoldingView> reserve = RunViews.Reserve(books);

        return new AdminRunDetail(
            simulation.Id,
            books.TradingSystem.Id,
            simulation.Name,
            simulation.State.ToString(),
            year,
            parameters.Years,
            run.Clock.CurrentAuction,
            parameters.AuctionsPerYear,
            run.Clock.IsAuctionOpen,
            run.Clock.State == SimulationState.Running,
            run.MessagingEnabled,
            yearOver ? TimeSpan.Zero : run.Clock.TimeLeftInYear,
            yearOver ? TimeSpan.Zero : run.Clock.TimeToAuctionOpen,
            yearOver ? TimeSpan.Zero : run.Clock.TimeToAuctionClose,
            ToParametersView(parameters),
            sectors,
            companies,
            units,
            leaderboard,
            prices,
            surrender,
            report.ThisYear,
            report.ToDate,
            books.Government.Revenue,
            reserve,
            simulation.State == SimulationState.YearEnded && simulation.CurrentYear >= parameters.Years)
        {
            TotalOffsetsAvailable = report.TotalOffsetsAvailable,
            SystemName = books.TradingSystem.Name,
            Systems =
            [
                .. simulation.Scopes.Select(scope => new AdminSystemView(
                    scope.TradingSystem.Id,
                    scope.TradingSystem.Name,
                    scope.Rules.Cap,
                    scope.Companies.Count,
                    scope.Units.Count)),
            ],
            OffsetsFromThisSystemThisYear = report.ThisYear.OffsetsFromThisSystem,
            OffsetsFromOtherSystemsThisYear = report.ThisYear.OffsetsFromOtherSystems,
            AverageOffsetPriceThisSystem = report.ThisYear.AverageOffsetPriceThisSystem,
            AverageOffsetPriceOtherSystems = report.ThisYear.AverageOffsetPriceOtherSystems,
            ReserveWithheldThisYear = report.ReserveWithheldThisYear,
            ReserveWithheldToDate = report.ReserveWithheldToDate,
            RuleChanges = [.. run.RuleChanges],
            FutureYears =
            [
                .. books.Allocation.Years.Where(each => each > simulation.CurrentYear).Select(each => new AdminFutureYearView(
                    each,
                    books.Allocation.CapForYear(each),
                    parameters.FreeAllocationShareFor(each),
                    books.Allocation.FreeAllocationForYear(each),
                    books.Allocation.AuctionableVolumeForYear(each),
                    books.Allocation.OffsetSupplyForYear(each))),
            ],
            LeaderboardYears = leaderboardYears,
            LiveAuction = simulation.CurrentYear >= 1 ? LiveAuction(run.MarketsFor(books.TradingSystem).Auctions.ForSection(year, run.Clock.CurrentAuction), run.Clock.IsAuctionOpen) : null,
            LiveBooks = LiveBooks(run, books, year),
            CompanyReports = simulation.CurrentYear >= 1
                ? [.. books.Companies.Select(company => new AdminCompanyReportView(
                    company.Name,
                    [.. Enumerable.Range(1, year).Select(each => books.Finance.YearReport(company, each))]))]
                : [],
            TimeToAutoResume = run.Clock.TimeToAutoResume,
            ExchangeAccess = parameters.ExchangeAccess,
            OtcAccess = parameters.OtcAccess,
            LeaderboardVisible = parameters.LeaderboardVisible,
        };
    }

    private static AdminLiveAuctionView LiveAuction(Auction auction, bool open) => new(
        auction.Year,
        auction.Sequence,
        open && !auction.IsCleared,
        auction.IsCleared,
        [
            .. auction.Lots.Select(lot =>
            {
                List<AuctionBid> bids = [.. auction.Bids.Where(bid => bid.Vintage == lot.Vintage)];

                return new AdminLiveLotView(
                    lot.Vintage,
                    lot.IsForward,
                    lot.Volume,
                    bids.Count,
                    bids.Select(bid => bid.Unit.Company).Distinct().Count(),
                    bids.Sum(bid => bid.Volume),
                    bids.Count == 0 ? null : bids.Max(bid => bid.Price),
                    auction.Results.FirstOrDefault(result => result.Vintage == lot.Vintage)?.ClearingPrice);
            }),
        ]);

    private static List<AdminLiveBookView> LiveBooks(HostedRun run, TradingSystemScope books, int year) =>
    [
        .. run.MarketsFor(books.TradingSystem).Exchange.Products.Select(product =>
        {
            OrderBook book = run.MarketsFor(books.TradingSystem).Exchange.Book(product);
            List<MarketTrade> trades =
            [
                .. books.Journal.In(year).Where(trade => trade.Channel == TradeChannel.Exchange && trade.Product == product),
            ];

            return new AdminLiveBookView(
                product.IsOffset ? ProductView.Offset : ProductView.Allowance(product.Vintage),
                book.BestBid,
                book.BestOffer,
                book.HasTraded ? book.LastTradePrice : null,
                book.OpenOrders.Count,
                book.OpenOrders.Where(order => order.Side == OrderSide.Buy).Sum(order => order.Remaining),
                book.OpenOrders.Where(order => order.Side == OrderSide.Sell).Sum(order => order.Remaining),
                trades.Count,
                trades.Sum(trade => trade.Volume));
        }),
    ];

    private static List<AdminLeaderView> LeaderRows(IReadOnlyList<LeaderboardEntry> ranked) =>
    [
        .. ranked.Select(entry => new AdminLeaderView(
            entry.Rank,
            entry.Company.Name,
            string.Join(", ", entry.Company.Units.Select(unit => unit.Name)),
            entry.Company.Owner.Name,
            entry.OverallMarginalCostOfCompliance,
            entry.FinalPosition,
            entry.IsAutomated)
        {
            Sector = entry.Company.Sector.Name,
            Penalties = entry.Penalties,
        }),
    ];

    private static AdminParametersView ToParametersView(Parameters parameters) => new(
        parameters.Cap,
        parameters.AnnualCapReductionRate,
        parameters.FreeAllocationShare,
        parameters.Years,
        parameters.OffsetUsageLimit,
        parameters.BankingLimit,
        parameters.PenaltyPerTonne,
        parameters.PenaltyAllowanceDebit,
        parameters.AuctionFloorPrice,
        parameters.AuctionCeilingPrice,
        parameters.AuctionsPerYear,
        parameters.YearLength,
        parameters.AuctionDuration,
        parameters.TradingOpenShareOfYear,
        parameters.VolatilityBand,
        parameters.OverdraftInterestRate,
        parameters.GovernmentReserveToAuctionPercent,
        parameters.ForwardVintageShare,
        [.. parameters.BausGrowthBySector.Select(growth => new AdminGrowthView(growth.Sector, growth.MinAnnualRate, growth.MaxAnnualRate))],
        parameters.CurrencyCode,
        parameters.CurrencySymbol);

}
