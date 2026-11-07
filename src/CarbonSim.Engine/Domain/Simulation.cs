using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Randomness;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Domain;

/// <summary>
/// The root of one training run: the trading systems being played, the players taking part,
/// and the clock state. Everything the engine later mutates (the clock, markets, allocation)
/// hangs off this object, so it is the single place a hosted service holds.
/// </summary>
/// <remarks>
/// A simulation with one trading system is also that system's scope, so the engine's modules read
/// the run exactly as they always did. A run with several systems reads the books through
/// <see cref="ScopeFor"/>; the shorthand members here refuse rather than answer for the first system.
/// </remarks>
public sealed class Simulation : ISystemScope
{
    private readonly Dictionary<int, Unit> _unitsById;
    private readonly Dictionary<int, Company> _companiesById;
    private readonly Dictionary<int, Player> _playersById;
    private readonly Dictionary<string, Sector> _sectorsByName;

    private Simulation(
        Guid id,
        string name,
        ulong seed,
        SimulationRandom random,
        IReadOnlyList<TradingSystem> tradingSystems,
        IReadOnlyList<Player> players)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A simulation needs a name.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(tradingSystems);
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(random);

        if (tradingSystems.Count == 0)
        {
            throw new ArgumentException("A simulation needs at least one trading system.", nameof(tradingSystems));
        }

        // One clock, one exercise: every system runs the same years on the same sections, so the
        // clock can name an auction by year and section for all of them. Assumption: the original's
        // clock is the exercise's, not a system's, so a scenario that gave two systems different
        // year lengths or auction counts would have no single clock to drive.
        RequireOneClockShape(tradingSystems);

        Id = id;
        Name = name.Trim();
        Seed = seed;
        Random = random;
        TradingSystems = tradingSystems;
        Players = players;
        Companies = [.. tradingSystems.SelectMany(system => system.Companies)];
        Units = [.. tradingSystems.SelectMany(system => system.Units)];
        Sectors = [.. tradingSystems.SelectMany(system => system.Sectors).DistinctBy(sector => sector.Name)];

        _unitsById = Index(Units, unit => unit.Id, "unit");
        _companiesById = Index(Companies, company => company.Id, "company");
        _playersById = Index(Players, player => player.Id, "player");
        _sectorsByName = new Dictionary<string, Sector>(StringComparer.Ordinal);

        foreach (Sector sector in Sectors)
        {
            _sectorsByName.TryAdd(sector.Name, sector);
        }

        AttachPlayersToCompanies();

        // Scopes are built in the order the systems are listed, because each one draws its growth
        // from the run's single stream: that order is what makes a run reproducible.
        Scopes = [.. tradingSystems.Select(system => new TradingSystemScope(this, system))];
    }

    /// <summary>
    /// Starts a simulation from its seed. The identifier is derived from the seed, so the same
    /// seed always produces the same simulation and every draw in it comes from the one stream.
    /// </summary>
    public static Simulation Create(
        string name,
        ulong seed,
        IReadOnlyList<TradingSystem> tradingSystems,
        IReadOnlyList<Player> players)
    {
        return new Simulation(
            SimulationRandom.IdFromSeed(seed),
            name,
            seed,
            new SimulationRandom(seed),
            tradingSystems,
            players);
    }

    public Guid Id { get; private set; }

    /// <summary>The seed this run was created from; reporting it makes a run reproducible.</summary>
    public ulong Seed { get; private set; }

    /// <summary>The single random stream of the simulation; every draw in the engine comes from here.</summary>
    public SimulationRandom Random { get; }

    /// <summary>
    /// The per-system objects of every trading system, in the order the systems are listed. A company's
    /// books are its own system's scope; the single-system properties below are the shorthand a run with
    /// one system may keep using.
    /// </summary>
    public IReadOnlyList<TradingSystemScope> Scopes { get; }

    /// <inheritdoc />
    public IReadOnlyList<ISystemScope> AllSystems => Scopes;

    /// <summary>The scope one system's books and markets hang off.</summary>
    public TradingSystemScope ScopeFor(TradingSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);

        return Scopes.FirstOrDefault(scope => ReferenceEquals(scope.TradingSystem, system))
            ?? throw new KeyNotFoundException($"Trading system '{system.Name}' is not part of this simulation.");
    }

    /// <summary>The scope whose system the company belongs to: every per-system object is reached through it.</summary>
    public TradingSystemScope ScopeOf(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return ScopeFor(company.System);
    }

    /// <summary>The rules the clock runs on; it is the exercise's clock, so the first system's timeline stands for all.</summary>
    public Parameters ClockRules => TradingSystems[0].Parameters;

    /// <summary>Caps, free allocation and business-as-usual emissions for every year of the run's one system.</summary>
    public AllocationPlan Allocation => One().Allocation;

    /// <summary>What each unit has committed to: implemented projects and temporary shutdowns.</summary>
    public AbatementPortfolio Abatements => One().Abatements;

    /// <summary>Year-end reconciliation: what each company owed, surrendered, banked and lost.</summary>
    public ComplianceRegister Compliance => One().Compliance;

    /// <summary>What each company holds, per vintage and for offsets.</summary>
    public AllowanceLedger Ledger => One().Ledger;

    /// <summary>
    /// How what a company holds is split between its units. The ledger stays the company's; the
    /// allotments say which unit's share each tonne is, so a company can move its own units' shares
    /// around and the year end draws its surrender out of the units that hold them.
    /// </summary>
    public UnitAllotments Allotments => One().Allotments;

    /// <summary>The allowances the government keeps from the cap, and the money it raises.</summary>
    public GovernmentAccount Government => One().Government;

    /// <summary>Every movement of money, and the rules about what may be spent.</summary>
    public CashLedger Cash => One().Cash;

    /// <summary>The company books: operating profit, abatement result, interest.</summary>
    public CompanyFinance Finance => One().Finance;

    /// <summary>Every trade that has happened, for the reports and the price charts.</summary>
    public MarketJournal Journal => One().Journal;

    /// <summary>
    /// The single system's scope. A run with several systems has no one answer to "this run's books",
    /// so reading them here is refused rather than quietly answering for the first system: a caller
    /// holding a company asks <see cref="ScopeOf"/> instead.
    /// </summary>
    private TradingSystemScope One() => Scopes.Count == 1
        ? Scopes[0]
        : throw new InvalidOperationException(
            $"This simulation runs {Scopes.Count} trading systems; read the books through the company's system (ScopeOf) or ScopeFor.");

    public string Name { get; }

    public IReadOnlyList<TradingSystem> TradingSystems { get; }

    /// <summary>
    /// The one trading system of a single-system run, for the callers that still read the run rather
    /// than a company's scope. A run with several systems refuses this rather than picking one: the
    /// collar is changed per system through the run module, and every other reader goes through
    /// <see cref="ScopeFor"/>.
    /// </summary>
    public TradingSystem TradingSystem => TradingSystems.Count == 1
        ? TradingSystems[0]
        : throw new InvalidOperationException(
            $"This simulation runs {TradingSystems.Count} trading systems; read the rules through ScopeFor.");

    public Parameters Rules => TradingSystem.Parameters;

    public IReadOnlyList<Player> Players { get; }

    public IReadOnlyList<Company> Companies { get; }

    public IReadOnlyList<Unit> Units { get; }

    /// <summary>
    /// Bumped whenever an administrator changes a rule mid-run - the collar today. It is host
    /// state rather than a scenario setting: it exists so the bots can tell that the ground has
    /// moved under them and re-quote, and it is deliberately not part of a saved run.
    /// </summary>
    public int RulesRevision { get; set; }

    public IReadOnlyList<Sector> Sectors { get; }

    /// <summary>Where the clock has the simulation; <see cref="SimulationState.Pending"/> until year 1 begins.</summary>
    public SimulationState State { get; internal set; } = SimulationState.Pending;

    /// <summary>Virtual year the simulation is in, or 0 before year 1 starts.</summary>
    public int CurrentYear { get; internal set; }

    private Func<TimeSpan>? _yearOffset;

    /// <summary>How far into the current year the clock stands; zero for a run with no clock.</summary>
    public TimeSpan YearOffset => _yearOffset?.Invoke() ?? TimeSpan.Zero;

    /// <summary>The clock says where the year stands, so a trade can be stamped with its point in the year.</summary>
    internal void FollowClock(Func<TimeSpan> yearOffset) => _yearOffset = yearOffset;

    public Unit FindUnit(int id) => Find(_unitsById, id, "unit");

    /// <summary>
    /// Puts back the identity and clock state a snapshot was taken with. A restored simulation
    /// is built from the same seed, so everything the seed derives is already right; the
    /// identifier and the year are set explicitly rather than assumed, so a snapshot stays the
    /// source of truth even if the way they are derived ever changes.
    /// </summary>
    internal void Restore(SimulationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        Id = snapshot.Id;
        Seed = snapshot.Seed;
        State = snapshot.State;
        CurrentYear = snapshot.CurrentYear;
    }

    public Company FindCompany(int id) => Find(_companiesById, id, "company");

    public Player FindPlayer(int id) => Find(_playersById, id, "player");

    public Sector FindSector(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return _sectorsByName.TryGetValue(name, out Sector? sector)
            ? sector
            : throw new KeyNotFoundException($"This simulation has no sector named '{name}'.");
    }

    private static Dictionary<TKey, T> Index<T, TKey>(IReadOnlyList<T> items, Func<T, TKey> key, string kind)
        where TKey : notnull
    {
        Dictionary<TKey, T> index = [];

        foreach (T item in items)
        {
            TKey itemKey = key(item);

            if (!index.TryAdd(itemKey, item))
            {
                throw new ArgumentException(
                    $"Two {kind}s share the same identifier {itemKey}: '{index[itemKey]}' and '{item}'.",
                    kind);
            }
        }

        return index;
    }

    /// <summary>
    /// One clock drives every system, so the systems have to agree about the shape of a year: how many
    /// years it has, how many auctions each holds, how long the year is and how long a window stays
    /// open. Their caps, shares, collars and markets may all differ; only the timeline may not.
    /// </summary>
    private static void RequireOneClockShape(IReadOnlyList<TradingSystem> systems)
    {
        TradingSystem first = systems[0];

        foreach (TradingSystem system in systems.Skip(1))
        {
            Parameters mine = system.Parameters;
            Parameters reference = first.Parameters;

            if (mine.Years != reference.Years
                || mine.AuctionsPerYear != reference.AuctionsPerYear
                || mine.YearLength != reference.YearLength
                || mine.AuctionDuration != reference.AuctionDuration)
            {
                throw new ArgumentException(
                    $"Trading systems '{first.Name}' and '{system.Name}' must share the clock's shape "
                    + $"({reference.Years} years of {reference.YearLength} in {reference.AuctionsPerYear} auctions, "
                    + $"{reference.AuctionDuration} each); '{system.Name}' runs {mine.Years} years of {mine.YearLength} "
                    + $"in {mine.AuctionsPerYear} auctions, {mine.AuctionDuration} each.",
                    nameof(systems));
            }
        }
    }

    private static T Find<T>(Dictionary<int, T> index, int id, string kind)
        where T : class
    {
        return index.TryGetValue(id, out T? item)
            ? item
            : throw new KeyNotFoundException($"This simulation has no {kind} with id {id}.");
    }

    private void AttachPlayersToCompanies()
    {
        foreach (Company company in Companies)
        {
            if (!ReferenceEquals(_playersById.GetValueOrDefault(company.Owner.Id), company.Owner))
            {
                throw new ArgumentException(
                    $"Company '{company.Name}' is owned by '{company.Owner.Name}', who is not a player in this simulation.",
                    nameof(Companies));
            }

            company.Owner.AddCompany(company);
        }
    }

    public override string ToString() => Name;
}
