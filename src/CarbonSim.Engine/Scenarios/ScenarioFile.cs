namespace CarbonSim.Engine.Scenarios;

/// <summary>
/// Wire format of a scenario file. Every value is nullable so the loader can report what a
/// file is missing rather than failing on the first absent property.
/// </summary>
internal sealed class ScenarioFile
{
    public string? Name { get; set; }

    /// <summary>Seed for the simulation's random stream; the same seed reproduces the run.</summary>
    public ulong? Seed { get; set; }

    public ParametersFile? Parameters { get; set; }

    public List<SectorFile>? Sectors { get; set; }

    public List<CompanyFile>? Companies { get; set; }
}

internal sealed class ParametersFile
{
    public decimal? Cap { get; set; }

    public decimal? AnnualCapReductionRate { get; set; }

    public decimal? FreeAllocationShare { get; set; }

    public int? Years { get; set; }

    public decimal? OffsetUsageLimit { get; set; }

    public decimal? BankingLimit { get; set; }

    public decimal? PenaltyPerTonne { get; set; }

    public decimal? PenaltyAllowanceDebit { get; set; }

    public decimal? AuctionFloorPrice { get; set; }

    public decimal? AuctionCeilingPrice { get; set; }

    public int? AuctionsPerYear { get; set; }

    public decimal? YearLengthMinutes { get; set; }

    public decimal? AuctionDurationMinutes { get; set; }

    public decimal? VolatilityBand { get; set; }

    /// <summary>Yearly interest on a negative balance, as a fraction.</summary>
    public decimal? OverdraftInterestRate { get; set; }

    /// <summary>Share of the government reserve offered again at the next auction (absent means zero).</summary>
    public decimal? GovernmentReserveToAuctionPercent { get; set; }

    /// <summary>
    /// Share of the next year's volume sold forward in a year's last auction. Absent means the
    /// calibrated share, so a scenario written before this setting existed still plays that run.
    /// </summary>
    public decimal? ForwardVintageShare { get; set; }

    /// <summary>Whether players may use the exchange; absent means yes.</summary>
    public bool? ExchangeAccess { get; set; }

    /// <summary>Whether players may use the OTC market; absent means yes.</summary>
    public bool? OtcAccess { get; set; }

    /// <summary>Whether players see the leaderboard; absent means yes.</summary>
    public bool? LeaderboardVisible { get; set; }

    /// <summary>Whether players may put their own units on AutoTrade; absent means no.</summary>
    public bool? AiTradeAssistance { get; set; }

    /// <summary>Whether the clock stops after every auction until the trainer resumes it; absent means no.</summary>
    public bool? PauseAfterAuction { get; set; }

    /// <summary>Seconds a pause after an auction waits before resuming itself; absent or 0 waits for the trainer.</summary>
    public decimal? AutoResumeAfterAuctionSeconds { get; set; }

    /// <summary>Easy, Normal or Hard, in any case; absent means Normal.</summary>
    public string? AiDifficulty { get; set; }

    /// <summary>Whether the year end surrenders for every company; absent means yes.</summary>
    public bool? AutomaticSurrender { get; set; }

    /// <summary>Whether every unused allowance is banked whatever the banking limit; absent means no.</summary>
    public bool? UnlimitedBanking { get; set; }

    /// <summary>Multiple of the year's average allowance price a tonne short costs; absent or 0 means the fixed rate only.</summary>
    public decimal? CarbonPenaltyMultiplier { get; set; }

    /// <summary>Share of each vintage withheld from the auction schedule into the reserve; absent means none.</summary>
    public decimal? GovernmentReservePercent { get; set; }

    /// <summary>The most offsets carried into the next year, as a share of the obligation; absent means no limit.</summary>
    public decimal? OffsetCarryOverLimit { get; set; }

    /// <summary>How far an order without a price may move from the last trade; absent means the volatility band.</summary>
    public decimal? MarketOrderVariationLimit { get; set; }

    /// <summary>The free share for each year, first year first; absent means the one free share every year.</summary>
    public List<decimal>? FreeAllocationShareByYear { get; set; }

    /// <summary>How far a year's emissions may land from the forecast, either way; absent means not at all.</summary>
    public decimal? EmissionVariationRange { get; set; }

    /// <summary>Whether the cap comes down in a straight line rather than by a share of what is left; absent means not.</summary>
    public bool? LinearCapReduction { get; set; }

    /// <summary>The share of each later vintage a year's auctions sell, next year's first; absent means the one forward share.</summary>
    public List<decimal>? ForwardVintageShares { get; set; }

    /// <summary>Whether the year end banks what is left for a company surrendering by hand; absent means yes.</summary>
    public bool? AutomaticBanking { get; set; }

    /// <summary>Whether no credit limit binds and borrowing is free; absent means no.</summary>
    public bool? UnlimitedBudget { get; set; }

    /// <summary>The three-letter code the exercise's money is shown in; absent leaves it to the host.</summary>
    public string? CurrencyCode { get; set; }

    /// <summary>The sign written before an amount; absent writes none.</summary>
    public string? CurrencySymbol { get; set; }

    /// <summary>How many of the exercise's currency one unit of the scenario's amounts is worth; absent means 1.</summary>
    public decimal? ExchangeRate { get; set; }

    public List<BausGrowthFile>? BausGrowthBySector { get; set; }
}

internal sealed class BausGrowthFile
{
    public string? Sector { get; set; }

    public decimal? MinAnnualRate { get; set; }

    public decimal? MaxAnnualRate { get; set; }
}

internal sealed class SectorFile
{
    public string? Name { get; set; }

    public decimal? EmissionShare { get; set; }

    /// <summary>The share of this sector's slice of the cap given free; absent takes the system's share.</summary>
    public decimal? FreeAllocationShare { get; set; }

    /// <summary>How far this sector's emissions may land from the forecast each year; absent takes the system's range.</summary>
    public decimal? EmissionVariationRange { get; set; }

    /// <summary>Tonnes per unit of normal operating profit each unit is allocated free in year 1; absent allocates by share.</summary>
    public decimal? CarbonIntensityTarget { get; set; }

    /// <summary>How the intensity target moves each year, as a share; absent means it stays where it is.</summary>
    public decimal? CarbonIntensityGrowth { get; set; }

    /// <summary>The share of the sector's companies the bots run, the last ones first; absent keeps each company's ownerKind.</summary>
    public decimal? AiShare { get; set; }

    /// <summary>Easy, Normal or Hard, in any case, for this sector's bots; absent takes the exercise's difficulty.</summary>
    public string? AiDifficulty { get; set; }

    public List<AbatementOptionFile>? AbatementOptions { get; set; }
}

/// <summary>
/// An abatement project as a scenario author writes it: sized as a share of the unit's
/// baseline emissions and priced per tonne, so one menu serves every unit in a sector. The
/// loader materialises it into per-unit absolute tonnes and money.
/// </summary>
internal sealed class AbatementOptionFile
{
    public string? Code { get; set; }

    public string? Name { get; set; }

    public decimal? AnnualReductionShare { get; set; }

    public decimal? UpfrontCostPerTonne { get; set; }

    public decimal? AnnualNetRevenuePerTonne { get; set; }

    public decimal? ImplementationYears { get; set; }

    public int? LifetimeYears { get; set; }
}

internal sealed class CompanyFile
{
    public string? Name { get; set; }

    public string? Sector { get; set; }

    /// <summary>"human" or "ai"; anything else is rejected.</summary>
    public string? OwnerKind { get; set; }

    /// <summary>Starting cash, in simulation currency.</summary>
    public decimal? Capital { get; set; }

    /// <summary>How far below zero the company's balance may go.</summary>
    public decimal? OverdraftLimit { get; set; }

    public List<UnitFile>? Units { get; set; }
}

internal sealed class UnitFile
{
    public string? Name { get; set; }

    public decimal? BaselineEmissions { get; set; }

    /// <summary>What the unit earns in a normal year, before abatement and compliance.</summary>
    public decimal? NormalOperatingProfit { get; set; }

    /// <summary>How generously the unit was allocated when the sector's free cake is shared out.</summary>
    public decimal? AllocationFactor { get; set; }

    /// <summary>The share of its emissions the unit is handed in offsets each year (0 when absent).</summary>
    public decimal? OffsetSupplyShare { get; set; }

    /// <summary>The most of its emissions abatement may remove, as a share (absent means all of them).</summary>
    public decimal? MaximumAbatementShare { get; set; }

    /// <summary>Whether a project that has run its life may be bought again (absent means no).</summary>
    public bool? AllowReimplement { get; set; }

    /// <summary>Projects of the unit's own, beside its sector's menu, written the way a sector's are.</summary>
    public List<AbatementOptionFile>? AbatementOptions { get; set; }
}
