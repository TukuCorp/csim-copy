using System.Globalization;
using CarbonSim.Engine.Bots;

namespace CarbonSim.Engine.Domain;

/// <summary>
/// The numbers an administrator configures for one trading system before the simulation
/// starts. Held by the trading system, not by the scenario, so a future multi-system
/// simulation can run each ETS under its own rules.
/// </summary>
/// <remarks>
/// Value equality covers the fixed-width members; <see cref="BausGrowthBySector"/> is a
/// list, so two parameter sets are only equal when they share that list instance. Compare
/// fields explicitly when testing scenario round-trips.
/// </remarks>
public sealed record Parameters
{
    /// <summary>Year-1 cap in tonnes CO2e; later years follow <see cref="AnnualCapReductionRate"/>.</summary>
    public required decimal Cap { get; init; }

    /// <summary>
    /// Share the cap falls by each year (0.03 = -3%/yr). A trainer may change it for the years not yet
    /// granted (SimulationRun.ChangeFutureYears), so it is settable by the run; the scenario loader
    /// insists on it and Validate checks it.
    /// </summary>
    public decimal AnnualCapReductionRate { get; internal set; }

    /// <summary>
    /// The cap's path (audit B7): false, the default, takes <see cref="AnnualCapReductionRate"/> off what
    /// is left each year; true takes that share of the first year's cap off every year, a straight line.
    /// </summary>
    public bool LinearCapReduction { get; init; }

    /// <summary>
    /// The yearly rate that brings the last year's cap to <paramref name="target"/> below the first
    /// year's (catalog `TargetEmissionsReductionsAtEndOfSimulation`), on the path given. A one-year
    /// simulation has no later year to reduce, so its rate is zero.
    /// </summary>
    public static decimal AnnualRateForTarget(decimal target, int years, bool linear)
    {
        if (target is < 0m or >= 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(target), target, "A reduction target is a share of the first year's cap, at least 0 and below 1.");
        }

        if (years <= 1 || target == 0m)
        {
            return 0m;
        }

        // The geometric root is taken in floating point and rounded to six places, finer than any
        // rate a trainer types or a screen shows.
        return linear
            ? Math.Round(target / (years - 1), 6, MidpointRounding.AwayFromZero)
            : Math.Round(1m - (decimal)Math.Pow((double)(1m - target), 1d / (years - 1)), 6, MidpointRounding.AwayFromZero);
    }

    /// <summary>Share of the cap handed out free, per sector, fixed for all years up front.</summary>
    public required decimal FreeAllocationShare { get; init; }

    /// <summary>
    /// The free share year by year, first year first (glossary, "Free Allowance Allocation % This
    /// Year"), for an exercise that phases free allocation out. Empty means every year takes
    /// <see cref="FreeAllocationShare"/>; when given it names one share for every year.
    /// </summary>
    public IReadOnlyList<decimal> FreeAllocationShareByYear { get; internal set; } = [];

    /// <summary>The system's free share for one year: the schedule's, or the one share when there is none.</summary>
    public decimal FreeAllocationShareFor(int year) =>
        FreeAllocationShareByYear.Count >= year && year >= 1 ? FreeAllocationShareByYear[year - 1] : FreeAllocationShare;

    /// <summary>Number of virtual years in the simulation.</summary>
    public required int Years { get; init; }

    /// <summary>
    /// Business-as-usual growth band per sector, keyed by sector name. Settable by the run, like the
    /// cap's rate, for a trainer's change to the years not yet granted; Validate insists on one band.
    /// </summary>
    public IReadOnlyList<SectorBausGrowth> BausGrowthBySector { get; internal set; } = [];

    // The offset limit, the banking limit and the cash penalty are the trainer's end-of-year
    // modifications (SimulationRun.ChangeComplianceRules), so like the collar they are settable by
    // the run rather than init-only; the scenario loader insists on all three and Validate checks them.

    /// <summary>Share of a year's obligation that may be met with offsets.</summary>
    public decimal OffsetUsageLimit { get; internal set; }

    /// <summary>Share of the obligation a company may carry into the next year (1.0 = all of it).</summary>
    public decimal BankingLimit { get; internal set; }

    /// <summary>
    /// The most offsets a company may carry into the next year, as a share of the year's obligation
    /// (audit A5; glossary: offsets carry over "subject to limitations set by the Administrator").
    /// Null, the default, carries every offset over; the excess above the limit is forfeited at the
    /// year end, the way unbankable allowances are.
    /// </summary>
    public decimal? OffsetCarryOverLimit { get; init; }

    /// <summary>Cash penalty per tonne of uncovered obligation, in simulation currency.</summary>
    public decimal PenaltyPerTonne { get; internal set; }

    /// <summary>Allowances debited from the next year's allocation per tonne of uncovered obligation.</summary>
    public required decimal PenaltyAllowanceDebit { get; init; }

    /// <summary>
    /// The penalty multiplier tied to the market (catalog `CarbonPenaltyMultiplier`): above zero, a
    /// tonne short costs this multiple of the year's average allowance price whenever that is more
    /// than <see cref="PenaltyPerTonne"/>. Zero, the default, leaves the fixed rate as the whole rule.
    /// </summary>
    public decimal CarbonPenaltyMultiplier { get; init; }

    /// <summary>
    /// Lowest price an auction may clear at. The collar is the one part of the rules a live run may
    /// move, so these two are settable - internally, by the run module - rather than init-only, and a
    /// required member may not have a less visible setter. The scenario loader insists on both being
    /// in the file, and Validate rejects a ceiling that is not above the floor.
    /// </summary>
    public decimal AuctionFloorPrice { get; internal set; }

    /// <summary>Highest price an auction may clear at. See <see cref="AuctionFloorPrice"/>.</summary>
    public decimal AuctionCeilingPrice { get; internal set; }

    /// <summary>Number of auctions held inside one virtual year.</summary>
    public required int AuctionsPerYear { get; init; }

    /// <summary>Wall-clock length of one virtual year.</summary>
    public required TimeSpan YearLength { get; init; }

    /// <summary>Wall-clock length of a single auction window.</summary>
    public required TimeSpan AuctionDuration { get; init; }

    /// <summary>
    /// Share of the year during which auctions are open (0.45 = 45%). It is what the clock does -
    /// one window of <see cref="AuctionDuration"/> per auction - rather than a setting of its own,
    /// so the figure a screen shows cannot drift from the windows players actually get.
    /// </summary>
    public decimal TradingOpenShareOfYear => YearLength > TimeSpan.Zero
        ? (decimal)(AuctionDuration.TotalMinutes * AuctionsPerYear / YearLength.TotalMinutes)
        : 0m;

    /// <summary>How far a trade may move from the last price before it is rejected (0.10 = +/-10%).</summary>
    public required decimal VolatilityBand { get; init; }

    /// <summary>
    /// How far from the last trade an order without a price may be filled (catalog
    /// `MarketOrderVariationLimitPercent`); unset, market orders move as far as the band.
    /// </summary>
    public decimal? MarketOrderVariationLimit { get; init; }

    /// <summary>The band a market or triggered stop order trades in: its own limit, or the volatility band.</summary>
    public decimal MarketOrderBand => MarketOrderVariationLimit ?? VolatilityBand;

    /// <summary>
    /// How far a unit's emissions for a year may land from the forecast, either way (0.05 = +/-5%;
    /// catalog `EmissionVariationRange`). Drawn from the run's seeded stream as each year begins; zero,
    /// the default, draws nothing and every year emits its forecast.
    /// </summary>
    public decimal EmissionVariationRange { get; init; }

    /// <summary>Yearly interest charged on a negative balance (0.07 = 7%/yr).</summary>
    public required decimal OverdraftInterestRate { get; init; }

    /// <summary>
    /// Share of each vintage's auctionable volume the government withholds when the auctions are laid
    /// out (audit E12; catalog `GovernmentReservePercent`). It stays in the reserve, where
    /// <see cref="GovernmentReserveToAuctionPercent"/> may offer it again. Zero, the default, schedules
    /// the whole volume.
    /// </summary>
    public decimal GovernmentReservePercent { get; init; }

    /// <summary>
    /// Share of the government's reserve, including volume an auction could not sell, that is
    /// offered again in the next auction. Zero leaves the reserve untouched, as it was before
    /// this setting existed.
    /// </summary>
    public decimal GovernmentReserveToAuctionPercent { get; init; }

    /// <summary>What <see cref="ForwardVintageShare"/> is when a scenario says nothing about it.</summary>
    public const decimal DefaultForwardVintageShare = 0.20m;

    /// <summary>
    /// Share of the next year's auctionable volume a year's auctions offer between them as a forward
    /// vintage (0.20 = a fifth, a quarter of it in each of four auctions). It is a setting of the run rather than an argument to the schedule
    /// so that the host and every harness build the same run: the calibration measures a run that
    /// sells forward, and a scenario that says nothing plays the calibrated run.
    /// </summary>
    public decimal ForwardVintageShare { get; init; } = DefaultForwardVintageShare;

    /// <summary>
    /// The schedule of sales by vintage (catalog `ScheduleOfSalesByVintage`): the share of each later
    /// vintage a year's auctions sell between them, the next year's first. Empty, the default, leaves
    /// <see cref="ForwardVintageShare"/> of the next vintage as the whole schedule.
    /// </summary>
    public IReadOnlyList<decimal> ForwardVintageShares { get; init; } = [];

    /// <summary>The schedule the auctions are laid out on: <see cref="ForwardVintageShares"/>, or the one forward share.</summary>
    public IReadOnlyList<decimal> ForwardSchedule => ForwardVintageShares.Count > 0 ? ForwardVintageShares : [ForwardVintageShare];

    /// <summary>
    /// Whether players may use the exchange at all - the spec's administrative switch "Exchange
    /// market access: yes or no", for an exercise that introduces the markets in phases. Settable by
    /// the run (internally), like the collar, so an administrator can open a market between phases.
    /// </summary>
    public bool ExchangeAccess { get; internal set; } = true;

    /// <summary>Whether players may make and accept OTC offers ("OTC market access: yes or no").</summary>
    public bool OtcAccess { get; internal set; } = true;

    /// <summary>Whether players see the leaderboard ("Leaderboard: visible to players or not").</summary>
    public bool LeaderboardVisible { get; internal set; } = true;

    /// <summary>
    /// Whether players may put their own units on AutoTrade (the spec's "AI trade assistance";
    /// FAQ #7: "when enabled by the sim-administrator"). The trainer can switch any unit regardless.
    /// </summary>
    public bool AiTradeAssistance { get; internal set; }

    /// <summary>
    /// The scenario's request that the clock stop after every auction until the trainer resumes it
    /// (the spec's "pause after each"). A new run's clock takes it as its option; a saved run keeps
    /// the option with its clock, so this is read once, when the run is built.
    /// </summary>
    public bool PauseAfterAuction { get; init; }

    /// <summary>
    /// How long a pause after an auction lasts before the clock resumes itself (catalog
    /// `AutoResumeAfterAuctionSeconds`); zero leaves the pause to the trainer.
    /// </summary>
    public TimeSpan AutoResumeAfterAuction { get; init; }

    /// <summary>
    /// How sharp the exercise's bots are (the original's "AI Difficulty"). The fleet is built at it,
    /// and a bot added later by an AutoTrade switch plays at it too.
    /// </summary>
    public BotDifficulty AiDifficulty { get; init; } = BotDifficulty.Normal;

    /// <summary>
    /// Whether the year end surrenders for every company (the spec's surrender "automatic or
    /// manual"). Off, a human company surrenders only what it has set itself; AI companies always
    /// surrender for themselves.
    /// </summary>
    public bool AutomaticSurrender { get; init; } = true;

    /// <summary>
    /// The banking override: every unused allowance is banked, whatever <see cref="BankingLimit"/>
    /// says (catalog `AutomaticUnlimitedAllowanceBanking`).
    /// </summary>
    public bool UnlimitedBanking { get; init; }

    /// <summary>
    /// Whether the year end banks what a company has left (catalog `AutomaticAllowanceBanking`). Off, a
    /// company that surrenders by hand banks only the amount it set; AI companies always bank for themselves.
    /// </summary>
    public bool AutomaticBanking { get; init; } = true;

    /// <summary>
    /// The unlimited-budget switch (catalog `UnlimitedBudget`, "lock interest rate at 0%"): no company is
    /// held to its credit limit and borrowing is charged no interest.
    /// </summary>
    public bool UnlimitedBudget { get; init; }

    /// <summary>
    /// The three-letter code the exercise's money is shown in (catalog `CurrencyCode`); null leaves the
    /// currency to the host. The engine keeps every amount in one unit whatever this says.
    /// </summary>
    public string? CurrencyCode { get; init; }

    /// <summary>The sign written before an amount in the exercise's currency (catalog `CurrencySymbol`); null writes none.</summary>
    public string? CurrencySymbol { get; init; }

    /// <summary>
    /// How many of the exercise's currency one engine unit is worth (catalog `ExchangeRate`). One, the
    /// default, is a scenario written in the currency it is shown in.
    /// </summary>
    public decimal ExchangeRate { get; init; } = 1m;

    /// <summary>
    /// Returns one message per value that cannot be run, so an administrator sees every
    /// problem with a scenario in a single pass. Empty means the parameters are usable.
    /// </summary>
    public IReadOnlyList<string> Validate()
    {
        List<string> errors = [];

        if (Cap <= 0m)
        {
            errors.Add(Message("cap", "must be greater than zero", Cap));
        }

        if (AnnualCapReductionRate is < 0m or >= 1m)
        {
            errors.Add(Message("annualCapReductionRate", "must be between 0 and 1", AnnualCapReductionRate));
        }
        else if (LinearCapReduction && AnnualCapReductionRate * (Years - 1) > 1m)
        {
            errors.Add(Message("annualCapReductionRate", "would take a linear cap below zero before the last year", AnnualCapReductionRate));
        }

        if (FreeAllocationShare is < 0m or > 1m)
        {
            errors.Add(Message("freeAllocationShare", "must be between 0 and 1", FreeAllocationShare));
        }

        if (FreeAllocationShareByYear.Count > 0 && FreeAllocationShareByYear.Count != Years)
        {
            errors.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"freeAllocationShareByYear must give one share for each of the {Years} years (gave {FreeAllocationShareByYear.Count})."));
        }

        if (FreeAllocationShareByYear.Any(share => share is < 0m or > 1m))
        {
            errors.Add("freeAllocationShareByYear shares must each be between 0 and 1.");
        }

        if (Years < 1)
        {
            errors.Add(Message("years", "must be at least 1", Years));
        }

        ValidateBausGrowth(errors);

        if (OffsetUsageLimit is < 0m or > 1m)
        {
            errors.Add(Message("offsetUsageLimit", "must be between 0 and 1", OffsetUsageLimit));
        }

        if (BankingLimit is < 0m or > 1m)
        {
            errors.Add(Message("bankingLimit", "must be between 0 and 1", BankingLimit));
        }

        if (OffsetCarryOverLimit is { } carryOver and (< 0m or > 1m))
        {
            errors.Add(Message("offsetCarryOverLimit", "must be between 0 and 1", carryOver));
        }

        if (PenaltyPerTonne < 0m)
        {
            errors.Add(Message("penaltyPerTonne", "must not be negative", PenaltyPerTonne));
        }

        if (PenaltyAllowanceDebit < 0m)
        {
            errors.Add(Message("penaltyAllowanceDebit", "must not be negative", PenaltyAllowanceDebit));
        }

        if (CarbonPenaltyMultiplier < 0m)
        {
            errors.Add(Message("carbonPenaltyMultiplier", "must not be negative", CarbonPenaltyMultiplier));
        }

        // The exchange anchors its volatility band on the floor, and a band around zero is empty.
        if (AuctionFloorPrice <= 0m)
        {
            errors.Add(Message("auctionFloorPrice", "must be greater than zero", AuctionFloorPrice));
        }

        if (AuctionCeilingPrice <= AuctionFloorPrice)
        {
            errors.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"auctionCeilingPrice must be greater than auctionFloorPrice (was {AuctionCeilingPrice} against {AuctionFloorPrice})."));
        }

        if (AuctionsPerYear < 1)
        {
            errors.Add(Message("auctionsPerYear", "must be at least 1", AuctionsPerYear));
        }

        if (YearLength <= TimeSpan.Zero)
        {
            errors.Add("yearLength must be greater than zero.");
        }

        if (AuctionDuration <= TimeSpan.Zero)
        {
            errors.Add(Message("auctionDuration", "must be greater than zero", AuctionDuration));
        }
        else if (YearLength > TimeSpan.Zero && AuctionDuration >= YearLength)
        {
            errors.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"auctionDuration must be shorter than yearLength (was {AuctionDuration} against {YearLength})."));
        }

        if (VolatilityBand is <= 0m or > 1m)
        {
            errors.Add(Message("volatilityBand", "must be greater than 0 and at most 1", VolatilityBand));
        }

        if (MarketOrderVariationLimit is { } limit and (<= 0m or > 1m))
        {
            errors.Add(Message("marketOrderVariationLimit", "must be greater than 0 and at most 1", limit));
        }

        if (EmissionVariationRange is < 0m or >= 1m)
        {
            errors.Add(Message("emissionVariationRange", "must be at least 0 and below 1", EmissionVariationRange));
        }

        if (OverdraftInterestRate is < 0m or > 1m)
        {
            errors.Add(Message("overdraftInterestRate", "must be between 0 and 1", OverdraftInterestRate));
        }

        if (GovernmentReserveToAuctionPercent is < 0m or > 1m)
        {
            errors.Add(Message(
                "governmentReserveToAuctionPercent",
                "must be between 0 and 1",
                GovernmentReserveToAuctionPercent));
        }

        if (GovernmentReservePercent is < 0m or > 1m)
        {
            errors.Add(Message("governmentReservePercent", "must be between 0 and 1", GovernmentReservePercent));
        }

        if (AutoResumeAfterAuction < TimeSpan.Zero)
        {
            errors.Add(Message("autoResumeAfterAuctionSeconds", "must not be negative", AutoResumeAfterAuction.TotalSeconds));
        }

        if (ForwardVintageShare is < 0m or > 1m)
        {
            errors.Add(Message("forwardVintageShare", "must be between 0 and 1", ForwardVintageShare));
        }

        // A vintage is sold forward once by each of the years before it, so the shares together may
        // not sell more than the whole vintage.
        if (ForwardVintageShares.Any(share => share is < 0m or > 1m) || ForwardVintageShares.Sum() > 1m)
        {
            errors.Add("forwardVintageShares must each be between 0 and 1 and add up to no more than 1.");
        }

        ValidateCurrency(errors);

        return errors;
    }

    private void ValidateCurrency(List<string> errors)
    {
        if (CurrencyCode is { } code && (code.Length != 3 || !code.All(char.IsAsciiLetter)))
        {
            errors.Add($"currencyCode must be three letters (was \"{code}\").");
        }

        if (CurrencySymbol is { } symbol && (string.IsNullOrWhiteSpace(symbol) || symbol.Length > 4))
        {
            errors.Add($"currencySymbol must be one to four characters (was \"{symbol}\").");
        }

        if (ExchangeRate <= 0m)
        {
            errors.Add(Message("exchangeRate", "must be greater than zero", ExchangeRate));
        }

        if (CurrencyCode is null && (CurrencySymbol is not null || ExchangeRate != 1m))
        {
            errors.Add("currencySymbol and exchangeRate need a currencyCode to go with them.");
        }
    }

    private void ValidateBausGrowth(List<string> errors)
    {
        if (BausGrowthBySector.Count == 0)
        {
            errors.Add("bausGrowthBySector must give a growth band for at least one sector.");
            return;
        }

        foreach (SectorBausGrowth growth in BausGrowthBySector)
        {
            if (string.IsNullOrWhiteSpace(growth.Sector))
            {
                errors.Add("bausGrowthBySector entries must name a sector.");
                continue;
            }

            if (growth.MinAnnualRate <= -1m)
            {
                errors.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"bausGrowthBySector entry for '{growth.Sector}' must have rates greater than -1 (was {growth.MinAnnualRate})."));
            }

            if (growth.MinAnnualRate > growth.MaxAnnualRate)
            {
                errors.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"bausGrowthBySector entry for '{growth.Sector}' must have minAnnualRate no greater than maxAnnualRate (was {growth.MinAnnualRate} to {growth.MaxAnnualRate})."));
            }
        }
    }

    private static string Message<T>(string field, string requirement, T value)
        where T : struct, IFormattable
    {
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{field} {requirement} (was {value}).");
    }
}
