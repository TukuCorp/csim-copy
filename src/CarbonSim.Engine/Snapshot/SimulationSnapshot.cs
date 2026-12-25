using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;

namespace CarbonSim.Engine.Snapshot;

/// <summary>
/// Everything needed to rebuild one running simulation exactly, as plain records. A hosted
/// service writes this somewhere and reads it back; nothing here is a live engine object, so
/// the snapshot can be serialised, diffed or compared without dragging the engine along. The
/// sub-records hang off this one so a whole run is saved and reloaded in a single unit.
/// </summary>
/// <remarks>
/// Two rules keep a restore faithful. First, every value the engine ever drew from
/// <see cref="Randomness.SimulationRandom"/> is carried here, so a restore never re-draws and
/// cannot drift from the original. Second, <see cref="RandomState"/> is the stream position at
/// capture time, so the very next draw after a restore is the draw the original would have
/// made. Balances and sequences are stored as they stood rather than replayed, so replaying a
/// year's movements is never part of loading a run.
/// </remarks>
public sealed record SimulationSnapshot(
    Guid Id,
    string Name,
    ulong Seed,
    ulong RandomState,
    SimulationState State,
    int CurrentYear,
    IReadOnlyList<PlayerSnapshot> Players,
    IReadOnlyList<SystemSnapshot> Systems,
    ClockSnapshot Clock,
    BotsSnapshot? Bots)
{

    // ---- the one-system view ---------------------------------------------------------------
    // Most runs have one trading system, and a caller that saves, edits or reads one reads it
    // through these shorthands: each is the first system's value, and setting it replaces that
    // value and leaves any further systems alone.

    public TradingSystemSnapshot TradingSystem
    {
        get => Systems[0].TradingSystem;
        init => Systems = [Systems[0] with { TradingSystem = value }, .. Systems.Skip(1)];
    }

    public IReadOnlyList<SectorSnapshot> Sectors
    {
        get => Systems[0].Sectors;
        init => Systems = [Systems[0] with { Sectors = value }, .. Systems.Skip(1)];
    }

    public IReadOnlyList<CompanySnapshot> Companies
    {
        get => Systems[0].Companies;
        init => Systems = [Systems[0] with { Companies = value }, .. Systems.Skip(1)];
    }

    public IReadOnlyList<UnitSnapshot> Units
    {
        get => Systems[0].Units;
        init => Systems = [Systems[0] with { Units = value }, .. Systems.Skip(1)];
    }

    public AllocationPlanSnapshot Allocation
    {
        get => Systems[0].Allocation;
        init => Systems = [Systems[0] with { Allocation = value }, .. Systems.Skip(1)];
    }

    public AbatementPortfolioSnapshot Abatements
    {
        get => Systems[0].Abatements;
        init => Systems = [Systems[0] with { Abatements = value }, .. Systems.Skip(1)];
    }

    public AllowanceLedgerSnapshot Ledger
    {
        get => Systems[0].Ledger;
        init => Systems = [Systems[0] with { Ledger = value }, .. Systems.Skip(1)];
    }

    public GovernmentSnapshot Government
    {
        get => Systems[0].Government;
        init => Systems = [Systems[0] with { Government = value }, .. Systems.Skip(1)];
    }

    public CashLedgerSnapshot Cash
    {
        get => Systems[0].Cash;
        init => Systems = [Systems[0] with { Cash = value }, .. Systems.Skip(1)];
    }

    public ComplianceRegisterSnapshot Compliance
    {
        get => Systems[0].Compliance;
        init => Systems = [Systems[0] with { Compliance = value }, .. Systems.Skip(1)];
    }

    public MarketJournalSnapshot Journal
    {
        get => Systems[0].Journal;
        init => Systems = [Systems[0] with { Journal = value }, .. Systems.Skip(1)];
    }

    public ExchangeSnapshot Exchange
    {
        get => Systems[0].Exchange;
        init => Systems = [Systems[0] with { Exchange = value }, .. Systems.Skip(1)];
    }

    public OtcMarketSnapshot Otc
    {
        get => Systems[0].Otc;
        init => Systems = [Systems[0] with { Otc = value }, .. Systems.Skip(1)];
    }

    public AuctionScheduleSnapshot Auctions
    {
        get => Systems[0].Auctions;
        init => Systems = [Systems[0] with { Auctions = value }, .. Systems.Skip(1)];
    }

    public UnitAllotmentsSnapshot? Allotments
    {
        get => Systems[0].Allotments;
        init => Systems = [Systems[0] with { Allotments = value }, .. Systems.Skip(1)];
    }

}

/// <summary>
/// One trading system inside a saved run: its rules, the sectors, companies and units it covers, and
/// every book and market that belongs to it. A run with one system has one of these; a run with
/// several has one each, in the order the systems are listed, because that order is what the
/// allocation draws and the restores follow.
/// </summary>
public sealed record SystemSnapshot(
    TradingSystemSnapshot TradingSystem,
    IReadOnlyList<SectorSnapshot> Sectors,
    IReadOnlyList<CompanySnapshot> Companies,
    IReadOnlyList<UnitSnapshot> Units,
    AllocationPlanSnapshot Allocation,
    AbatementPortfolioSnapshot Abatements,
    AllowanceLedgerSnapshot Ledger,
    GovernmentSnapshot Government,
    CashLedgerSnapshot Cash,
    ComplianceRegisterSnapshot Compliance,
    MarketJournalSnapshot Journal,
    ExchangeSnapshot Exchange,
    OtcMarketSnapshot Otc,
    AuctionScheduleSnapshot Auctions)
{
    /// <summary>
    /// How each company's holdings were split between its units, unit by unit. Optional because a
    /// save made before the split was kept has none: such a run reloads with every unit holding
    /// nothing of its own, and the company's balances are what they were.
    /// </summary>
    public UnitAllotmentsSnapshot? Allotments { get; init; }
}

/// <summary>
/// One trading system's identity and rules. The sectors and companies it covers are on the
/// <see cref="SystemSnapshot"/> that carries it, because they belong to that system and not the run.
/// </summary>
public sealed record TradingSystemSnapshot(int Id, string Name, ParametersSnapshot Parameters);

/// <summary>The administrator's numbers for the trading system, as configured for this run.</summary>
public sealed record ParametersSnapshot(
    decimal Cap,
    decimal AnnualCapReductionRate,
    decimal FreeAllocationShare,
    int Years,
    IReadOnlyList<SectorBausGrowthSnapshot> BausGrowthBySector,
    decimal OffsetUsageLimit,
    decimal BankingLimit,
    decimal PenaltyPerTonne,
    decimal PenaltyAllowanceDebit,
    decimal AuctionFloorPrice,
    decimal AuctionCeilingPrice,
    int AuctionsPerYear,
    TimeSpan YearLength,
    TimeSpan AuctionDuration,
    decimal VolatilityBand,
    decimal OverdraftInterestRate,
    decimal GovernmentReserveToAuctionPercent,
    decimal ForwardVintageShare,
    bool ExchangeAccess = true,
    bool OtcAccess = true,
    bool LeaderboardVisible = true,
    bool AiTradeAssistance = false,
    BotDifficulty AiDifficulty = BotDifficulty.Normal,
    bool AutomaticSurrender = true,
    bool UnlimitedBanking = false,
    decimal CarbonPenaltyMultiplier = 0m,
    decimal? MarketOrderVariationLimit = null,
    IReadOnlyList<decimal>? FreeAllocationShareByYear = null,
    decimal EmissionVariationRange = 0m,
    bool LinearCapReduction = false,
    IReadOnlyList<decimal>? ForwardVintageShares = null,
    bool AutomaticBanking = true,
    bool UnlimitedBudget = false,
    string CurrencyCode = "USD",
    string CurrencySymbol = "$",
    decimal? OffsetCarryOverLimit = null,
    decimal GovernmentReservePercent = 0m,
    decimal OffsetsFromOtherSystemsLimit = 0m);

/// <summary>The growth band a sector's business-as-usual emissions were drawn from.</summary>
public sealed record SectorBausGrowthSnapshot(string Sector, decimal MinAnnualRate, decimal MaxAnnualRate);

/// <summary>A covered sector, with the abatement menu every unit in it draws from.</summary>
public sealed record SectorSnapshot(
    string Name,
    decimal EmissionShare,
    IReadOnlyList<AbatementMenuSnapshot> AbatementMenu,
    decimal? FreeAllocationShare = null,
    decimal? EmissionVariationRange = null,
    decimal? IntensityBenchmark = null,
    decimal? AiShare = null,
    BotDifficulty? AiDifficulty = null);

/// <summary>An abatement project as the scenario defines it for a sector, before being sized for a unit.</summary>
public sealed record AbatementMenuSnapshot(
    string Code,
    string Name,
    decimal AnnualReductionShare,
    decimal UpfrontCostPerTonne,
    decimal AnnualNetRevenuePerTonne,
    decimal ImplementationYears,
    int LifetimeYears);

/// <summary>A participant. Its companies are the ones naming it as owner in <see cref="CompanySnapshot"/>.</summary>
public sealed record PlayerSnapshot(int Id, string Name, PlayerKind Kind);

/// <summary>
/// A company as it stands: the identity, the sector and owner it belongs to, and the balances
/// its cash and allowance activity has left it with.
/// </summary>
/// <remarks>
/// Capital and escrow live here rather than on <see cref="CashLedgerSnapshot"/>, which holds
/// the movements that produced them; the two together are the ledger and its closing balance.
/// </remarks>
public sealed record CompanySnapshot(
    int Id,
    string Name,
    string SectorName,
    int OwnerPlayerId,
    decimal Capital,
    decimal EscrowedCash,
    decimal OverdraftLimit);

/// <summary>A unit and the abatement menu it was given, sized to its own baseline.</summary>
public sealed record UnitSnapshot(
    int Id,
    string Name,
    int CompanyId,
    decimal BaselineEmissions,
    decimal NormalOperatingProfit,
    bool AutoTrade,
    IReadOnlyList<AbatementOptionSnapshot> AbatementOptions)
{
    /// <summary>The most of its emissions the unit's abatement may remove; one for a save from before it was kept.</summary>
    public decimal MaximumAbatementShare { get; init; } = 1m;

    /// <summary>What the unit's share of its sector's free allocation is multiplied by; one for a save from before it was kept.</summary>
    public decimal AllocationFactor { get; init; } = 1m;

    /// <summary>Whether a project that has run its life may be bought again.</summary>
    public bool AllowReimplement { get; init; }

    /// <summary>What the unit produces in a year; null for a save from before it was kept.</summary>
    public decimal? AnnualOutput { get; init; }
}

/// <summary>An abatement project sized for the unit that can buy it.</summary>
public sealed record AbatementOptionSnapshot(
    string Code,
    string Name,
    decimal UpfrontCost,
    decimal AnnualReduction,
    decimal ImplementationYears,
    int LifetimeYears,
    decimal AnnualNetRevenue);

/// <summary>
/// What is being traded, as a kind and a vintage. <c>Product</c> is a struct the engine passes
/// around; this is its persisted form, never a dictionary key.
/// </summary>
public sealed record ProductSnapshot(ProductKind Kind, int Vintage)
{
    /// <summary>The persisted form of a vintaged allowance.</summary>
    public static ProductSnapshot Allowance(int vintage) => new(ProductKind.Allowance, vintage);

    /// <summary>The persisted form of an offset, which carries no vintage.</summary>
    public static ProductSnapshot Offset => new(ProductKind.Offset, 0);

    /// <summary>The engine product this snapshot stands for.</summary>
    public Product ToProduct() => new(Kind, Vintage);

    public override string ToString() => Kind == ProductKind.Offset ? "Offset" : $"Vintage {Vintage}";
}
