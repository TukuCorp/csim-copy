using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Randomness;
using CarbonSim.Engine.Reporting;

namespace CarbonSim.Engine.Domain;

/// <summary>
/// Everything the engine's modules read about the one trading system they serve: its rules, the
/// sectors and companies it covers, and the books, markets and regulators that keep its accounts.
/// A run with several systems has one scope per system, and a company's scope is its own system's,
/// which is what keeps two systems' caps, auctions and ledgers apart under one clock. A run with one
/// system exposes the same members on <see cref="Simulation"/>, so a single-system caller reads as it
/// always did.
/// </summary>
public interface ISystemScope
{
    TradingSystem TradingSystem { get; }

    Parameters Rules { get; }

    SimulationRandom Random { get; }

    SimulationState State { get; }

    int CurrentYear { get; }

    TimeSpan YearOffset { get; }

    int RulesRevision { get; }

    IReadOnlyList<Sector> Sectors { get; }

    IReadOnlyList<Company> Companies { get; }

    IReadOnlyList<Unit> Units { get; }

    /// <summary>Every system of the run, this one included, so a report can compare them.</summary>
    IReadOnlyList<ISystemScope> AllSystems { get; }

    AllocationPlan Allocation { get; }

    AbatementPortfolio Abatements { get; }

    ComplianceRegister Compliance { get; }

    AllowanceLedger Ledger { get; }

    /// <summary>How each company's holdings in this system are split between its units.</summary>
    UnitAllotments Allotments { get; }

    GovernmentAccount Government { get; }

    CashLedger Cash { get; }

    CompanyFinance Finance { get; }

    MarketJournal Journal { get; }

    Unit FindUnit(int id);

    Company FindCompany(int id);

    Sector FindSector(string name);
}
