using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Randomness;
using CarbonSim.Engine.Reporting;

namespace CarbonSim.Engine.Domain;

/// <summary>
/// One trading system's own books, laid out when the simulation is built: its allocation plan, its
/// abatement register, its compliance register, its allowance ledger and government account, its
/// cash book, its company finance and its market journal. The run's clock, random stream and state
/// are shared, because there is one exercise around the systems; everything here is per system, so
/// two systems under one clock clear their auctions and keep their books apart.
/// </summary>
public sealed class TradingSystemScope : ISystemScope
{
    private readonly Simulation _simulation;

    internal TradingSystemScope(Simulation simulation, TradingSystem system)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(system);

        _simulation = simulation;
        TradingSystem = system;

        Allocation = new AllocationPlan(this);
        Abatements = new AbatementPortfolio(this);
        Compliance = new ComplianceRegister(this);
        Ledger = new AllowanceLedger(this);
        Allotments = new UnitAllotments(this);
        Government = new GovernmentAccount(Allocation);
        Cash = new CashLedger(this);
        Finance = new CompanyFinance(this);
        Journal = new MarketJournal(this);
    }

    public TradingSystem TradingSystem { get; }

    public Parameters Rules => TradingSystem.Parameters;

    public SimulationRandom Random => _simulation.Random;

    public SimulationState State => _simulation.State;

    public int CurrentYear => _simulation.CurrentYear;

    public TimeSpan YearOffset => _simulation.YearOffset;

    public int RulesRevision => _simulation.RulesRevision;

    public IReadOnlyList<Sector> Sectors => TradingSystem.Sectors;

    public IReadOnlyList<Company> Companies => TradingSystem.Companies;

    public IReadOnlyList<Unit> Units => TradingSystem.Units;

    public IReadOnlyList<ISystemScope> AllSystems => _simulation.Scopes;

    public AllocationPlan Allocation { get; }

    public AbatementPortfolio Abatements { get; }

    public ComplianceRegister Compliance { get; }

    public AllowanceLedger Ledger { get; }

    public UnitAllotments Allotments { get; }

    public GovernmentAccount Government { get; }

    public CashLedger Cash { get; }

    public CompanyFinance Finance { get; }

    public MarketJournal Journal { get; }

    public Unit FindUnit(int id) => _simulation.FindUnit(id);

    public Company FindCompany(int id) => _simulation.FindCompany(id);

    public Sector FindSector(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return Sectors.FirstOrDefault(sector => string.Equals(sector.Name, name, StringComparison.Ordinal))
            ?? throw new KeyNotFoundException($"Trading system '{TradingSystem.Name}' has no sector named '{name}'.");
    }

    public override string ToString() => TradingSystem.Name;
}
