using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;

namespace CarbonSim.Web.Admin;

/// <summary>
/// One run as the administrator's list sees it: enough to choose between runs without reading
/// any of them in full.
/// </summary>
public sealed record AdminRunSummary(
    Guid Id,
    string Name,
    string State,
    int Year,
    int Years,
    int Companies,
    int HumanCompanies,
    int Units,
    bool MessagingEnabled);

/// <summary>One saved run on the shelf, as the repository reports it.</summary>
public sealed record AdminSavedRun(Guid Id, string Name, string State, int CurrentYear, bool Live);

public sealed record AdminGrowthView(string Sector, decimal MinAnnualRate, decimal MaxAnnualRate);

/// <summary>The parameters the run is governed by, for the console's read-only summary.</summary>
public sealed record AdminParametersView(
    decimal Cap,
    decimal AnnualCapReductionRate,
    decimal FreeAllocationShare,
    int Years,
    decimal OffsetUsageLimit,
    decimal BankingLimit,
    decimal PenaltyPerTonne,
    decimal PenaltyAllowanceDebit,
    decimal AuctionFloorPrice,
    decimal AuctionCeilingPrice,
    int AuctionsPerYear,
    TimeSpan YearLength,
    TimeSpan AuctionDuration,
    decimal TradingOpenShareOfYear,
    decimal VolatilityBand,
    decimal OverdraftInterestRate,
    decimal GovernmentReserveToAuctionPercent,
    decimal ForwardVintageShare,
    IReadOnlyList<AdminGrowthView> BausGrowth,
    string CurrencyCode = "USD",
    string CurrencySymbol = "$");

/// <summary>A year whose free allocation has not been granted yet, as the plan now stands for it.</summary>
public sealed record AdminFutureYearView(
    int Year,
    decimal Cap,
    decimal FreeAllocationShare,
    decimal FreeAllocation,
    decimal Auctionable,
    decimal OffsetSupply);

public sealed record AdminAbatementOptionView(
    int Index,
    string Code,
    string Name,
    decimal AnnualReduction,
    decimal UpfrontCost,
    decimal ImplementationYears,
    int LifetimeYears,
    decimal AnnualNetRevenue,
    bool Implemented);

public sealed record AdminSectorView(
    string Name,
    decimal EmissionShare,
    int Units,
    decimal FreeAllocationThisYear)
{
    /// <summary>The sector's projects as they stand, which Edit Abatement starts from.</summary>
    public IReadOnlyList<AbatementMenu> AbatementMenu { get; init; } = [];
    /// <summary>An intensity target in tCO2e per unit of output, or null where the sector allocates by share.</summary>
    public decimal? IntensityBenchmark { get; init; }
    /// <summary>The share of the sector companies run by bots, or null where the draft was arranged by hand.</summary>
    public decimal? AiShare { get; init; }
    /// <summary>How sharp the sector bots are, or null for the exercise-wide difficulty.</summary>
    public string? AiDifficulty { get; init; }
}

public sealed record AdminCompanyView(
    int Id,
    string Name,
    string Sector,
    string Owner,
    bool Automated,
    decimal Capital,
    decimal Emissions,
    decimal Obligation,
    decimal FreeAllocation,
    decimal Shortfall,
    decimal CostOfCompliance,
    decimal MarginalCost,
    decimal FinalPosition,
    bool Reconciled,
    decimal PenaltyCash);

public sealed record AdminUnitView(
    int Id,
    string Name,
    string Company,
    string Sector,
    decimal BaselineEmissions,
    decimal FreeAllocation,
    decimal ForecastEmissions,
    decimal Reduction,
    bool Automated,
    bool AutoTrade,
    bool ShutDown,
    int ImplementedCount,
    int CompanyId,
    IReadOnlyList<AdminAbatementOptionView> Opportunities)
{
    /// <summary>What the unit produces in a year, or null where no benchmark reads it.</summary>
    public decimal? AnnualOutput { get; init; }
    /// <summary>Allowances of every vintage this unit's own share of its company's holdings includes.</summary>
    public decimal AllowanceAllotted { get; init; }
    /// <summary>Offsets this unit's own share of its company's holdings includes.</summary>
    public decimal OffsetAllotted { get; init; }
    /// <summary>
    /// How a picker names this unit: the company it belongs to first, and the unit only where its
    /// own name says something the company's does not. A scenario usually names a one-unit company
    /// after the company itself, so "name (company)" would read "Delta Power (Delta Power)".
    /// </summary>
    public string Label => Display.CompanyUnit(Company, Name, Automated);
}

public sealed record AdminLeaderView(
    int Rank,
    string Company,
    string Unit,
    string Player,
    decimal MarginalCost,
    decimal FinalPosition,
    bool Automated)
{
    /// <summary>The company's sector, for the board's sector filter.</summary>
    public string Sector { get; init; } = string.Empty;

    /// <summary>The cash penalties the company paid over the board's period.</summary>
    public decimal Penalties { get; init; }
}

/// <summary>
/// The auction of the current section as the trainer watches it (catalog `LiveAllowanceAuctionUpdates`):
/// each lot with how many bids it has drawn, from how many companies, for how much, and the best price.
/// </summary>
public sealed record AdminLiveAuctionView(int Year, int Sequence, bool Open, bool Cleared, IReadOnlyList<AdminLiveLotView> Lots);

public sealed record AdminLiveLotView(
    int Vintage,
    bool IsForward,
    decimal Offered,
    int Bids,
    int Bidders,
    decimal BidVolume,
    decimal? HighestBid,
    decimal? ClearingPrice);

/// <summary>One exchange book as the trainer watches it (catalog `ExchangeMarketLiveUpdates`).</summary>
public sealed record AdminLiveBookView(
    ProductView Product,
    decimal? BestBid,
    decimal? BestOffer,
    decimal? LastTrade,
    int RestingOrders,
    decimal BidVolume,
    decimal AskVolume,
    int TradesThisYear,
    decimal VolumeThisYear);

/// <summary>One company's end-of-year reports, a year each.</summary>
public sealed record AdminCompanyReportView(string Company, IReadOnlyList<CarbonSim.Engine.Finance.CompanyYearReport> Years);

/// <summary>The leaderboard for one year of the run (catalog `LeaderboardYear_X`).</summary>
public sealed record AdminLeaderYearView(int Year, IReadOnlyList<AdminLeaderView> Rows);

/// <summary>One virtual year's trading, for the historical average price report.</summary>
public sealed record AdminPriceView(
    int Year,
    decimal AllowanceVolume,
    decimal AllowanceAverage,
    decimal OffsetVolume,
    decimal OffsetAverage,
    decimal? AuctionAverage,
    decimal? AuctionLow,
    decimal? AuctionHigh,
    int Trades);

public sealed record AdminSurrenderView(
    int CompanyId,
    string Company,
    string Units,
    decimal Emissions,
    decimal Obligation,
    decimal Covered,
    decimal AllowancesSurrendered,
    decimal OffsetsSurrendered,
    decimal Banked,
    decimal Forfeited,
    decimal Shortfall,
    decimal PenaltyCash,
    bool Reconciled)
{
    /// <summary>
    /// Under manual surrender, whether a human company has set its surrender for the year; null
    /// where the year end surrenders for the company.
    /// </summary>
    public bool? HasSetSurrender { get; init; }
}

/// <summary>Everything the console shows for one run, gathered while its gate was held.</summary>
public sealed record AdminSystemView(int Id, string Name, decimal Cap, int Companies, int Units);

public sealed record AdminRunDetail(
    Guid Id,
    int SystemId,
    string Name,
    string State,
    int Year,
    int Years,
    int Auction,
    int AuctionsPerYear,
    bool AuctionOpen,
    bool ClockRunning,
    bool MessagingEnabled,
    TimeSpan TimeLeftInYear,
    TimeSpan TimeToAuctionOpen,
    TimeSpan TimeToAuctionClose,
    AdminParametersView Parameters,
    IReadOnlyList<AdminSectorView> Sectors,
    IReadOnlyList<AdminCompanyView> Companies,
    IReadOnlyList<AdminUnitView> Units,
    IReadOnlyList<AdminLeaderView> Leaderboard,
    IReadOnlyList<AdminPriceView> Prices,
    IReadOnlyList<AdminSurrenderView> Surrender,
    SystemTotals ThisYear,
    SystemTotals ToDate,
    decimal GovernmentRevenue,
    IReadOnlyList<HoldingView> GovernmentReserve,
    bool CanEndSimulation)
{
    /// <summary>The chosen system's name, which the console's picker shows.</summary>
    public string SystemName { get; init; } = string.Empty;

    /// <summary>Every trading system of the run, so the console can offer "Choose System".</summary>
    public IReadOnlyList<AdminSystemView> Systems { get; init; } = [];

    /// <summary>The offsets the scenario hands out over the whole run.</summary>
    public decimal TotalOffsetsAvailable { get; init; }

    /// <summary>Allowances withheld from this year's schedule for the government reserve.</summary>
    public decimal ReserveWithheldThisYear { get; init; }

    /// <summary>Allowances withheld from the schedule for the reserve over the years so far.</summary>
    public decimal ReserveWithheldToDate { get; init; }

    /// <summary>Every change an administrator has made to this run's rules, newest last.</summary>
    public IReadOnlyList<RuleChange> RuleChanges { get; init; } = [];

    /// <summary>The years not yet granted, which the end-of-year modifications may still change.</summary>
    public IReadOnlyList<AdminFutureYearView> FutureYears { get; init; } = [];

    /// <summary>The auction of the current section, or null before the first year.</summary>
    public AdminLiveAuctionView? LiveAuction { get; init; }

    /// <summary>Every exchange book, with this year's trading in it.</summary>
    public IReadOnlyList<AdminLiveBookView> LiveBooks { get; init; } = [];

    /// <summary>Every company's end-of-year report, for each year that has started.</summary>
    public IReadOnlyList<AdminCompanyReportView> CompanyReports { get; init; } = [];

    /// <summary>The board for each year that has started, beside the whole-run board.</summary>
    public IReadOnlyList<AdminLeaderYearView> LeaderboardYears { get; init; } = [];

    /// <summary>How long until a pause after an auction resumes itself, or null when none is pending.</summary>
    public TimeSpan? TimeToAutoResume { get; init; }

    /// <summary>Whether players may use the exchange right now.</summary>
    public bool ExchangeAccess { get; init; } = true;

    /// <summary>Whether players may use the OTC market right now.</summary>
    public bool OtcAccess { get; init; } = true;

    /// <summary>Whether players see the leaderboard right now.</summary>
    public bool LeaderboardVisible { get; init; } = true;

    /// <summary>The offsets surrendered this year that this system issued, and that another system issued.</summary>
    public decimal OffsetsFromThisSystemThisYear { get; init; }

    public decimal OffsetsFromOtherSystemsThisYear { get; init; }

    public decimal AverageOffsetPriceThisSystem { get; init; }

    public decimal AverageOffsetPriceOtherSystems { get; init; }

    /// <summary>
    /// Whether the clock may be let run again: a year paused mid-flight, or a halt the trainer
    /// took while there was still time on the clock.
    /// </summary>
    public bool CanResume =>
        (State is "Paused" or "PausedAfterAuction" or "TradingHalted") && !YearIsOver;

    /// <summary>
    /// Whether the clock halted because the year used up its time. There is nothing to resume
    /// into; the year has to be closed and the next one opened.
    /// </summary>
    public bool YearIsOver => State == "TradingHalted" && TimeLeftInYear <= TimeSpan.Zero;

    /// <summary>
    /// Whether the console has anything to count down. A closed year, a finished simulation or a
    /// year whose time is up has none, so the clock card shows the state rather than the numbers.
    /// </summary>
    public bool CountdownsApply => State is not ("YearEnded" or "GameEnded") && !YearIsOver;
}

/// <summary>What the registration gate currently allows, for the console's setup screen.</summary>
public sealed record AdminRegistrationView(bool Open, string Pin);

/// <summary>One currency the setup may play an exercise in (catalog <c>AddCurrency</c>).</summary>
public sealed record AdminCurrencyView(string Code, string Symbol, int Decimals, bool InUse);

/// <summary>The console's whole picture: who is signed in, the runs on offer, one run in detail.</summary>
public sealed record AdminSnapshot(
    bool IsAdministrator,
    string? AccountName,
    string? Error,
    string? Status,
    IReadOnlyList<AdminRunSummary> Runs,
    IReadOnlyList<AdminSavedRun> Saved,
    Guid? RunId,
    AdminRunDetail? Run,
    AdminRegistrationView Registration)
{
    public static AdminSnapshot Denied(string? accountName) => new(
        false,
        accountName,
        null,
        null,
        [],
        [],
        null,
        null,
        new AdminRegistrationView(false, string.Empty));
}

/// <summary>What the server page shows: health, version, database, logs and run counts.</summary>
public sealed record ServerStatusView(
    bool Healthy,
    string Version,
    string DatabaseProvider,
    long? DatabaseSizeBytes,
    int LiveRuns,
    int SavedRuns,
    IReadOnlyList<string> RecentLogs,
    DateTimeOffset CheckedAt);

/// <summary>What a database reset kept: the backup file and how many saved exercises went.</summary>
public sealed record ResetDatabaseResult(string BackupFileName, string BackupPath, int DeletedRuns);

/// <summary>
/// A control refused because live exercises are on the shelf. The count is what the page reports
/// instead of offering the control (lesson 2): the trainer unloads or finishes those runs first.
/// </summary>
public sealed class AdminBusyException(int liveRuns, string message) : InvalidOperationException(message)
{
    public int LiveRuns { get; } = liveRuns;
}

/// <summary>One report the console can export as CSV.</summary>
public static class AdminReport
{
    public const string System = "system";
    public const string Companies = "companies";
    public const string Units = "units";
    public const string Prices = "prices";
    public const string Leaderboard = "leaderboard";
    public const string CompanyReports = "company-reports";

    public static readonly IReadOnlyList<string> All = [System, Companies, Units, Prices, Leaderboard, CompanyReports];

    public static bool IsKnown(string report) => All.Contains(report, StringComparer.OrdinalIgnoreCase);
}
