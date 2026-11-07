using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;

namespace CarbonSim.Engine.Reporting;

/// <summary>
/// The system report an administrator and the players both look at: what the fleet is emitting,
/// what it surrendered, what the markets did, what abatement it undertook, and what penalties
/// fell — for the year in question and for the run so far.
/// </summary>
public sealed class SystemReport
{
    private SystemReport(int year, SystemTotals thisYear, SystemTotals toDate, decimal totalOffsetsAvailable)
    {
        Year = year;
        ThisYear = thisYear;
        ToDate = toDate;
        TotalOffsetsAvailable = totalOffsetsAvailable;
    }

    public int Year { get; }

    public SystemTotals ThisYear { get; }

    public SystemTotals ToDate { get; }

    /// <summary>
    /// The offsets the scenario hands out over the whole run (catalog `TotalOffsetsAvailable`), the
    /// system-level supply beside the year's allocation; what the trainer disburses by hand is extra.
    /// </summary>
    public decimal TotalOffsetsAvailable { get; }

    /// <summary>Allowances this year's auctions could not offer because the administrator withheld them.</summary>
    public decimal ReserveWithheldThisYear { get; init; }

    /// <summary>Allowances withheld from the auction schedule over the years up to and including this one.</summary>
    public decimal ReserveWithheldToDate { get; init; }

    public static SystemReport For(ISystemScope simulation, int year)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        RequireYear(simulation, year);

        return new SystemReport(
            year,
            Totals(simulation, year, year),
            Totals(simulation, 1, year),
            simulation.Allocation.Years.Sum(simulation.Allocation.OffsetSupplyForYear))
        {
            ReserveWithheldThisYear = Withheld(simulation, year),
            ReserveWithheldToDate = Enumerable.Range(1, year).Sum(withheld => Withheld(simulation, withheld)),
        };
    }

    /// <summary>
    /// What the administrator's reserve share takes out of one year's schedule (catalog
    /// `GovernmentReservePercent`), in whole tonnes as the auctions offer them.
    /// </summary>
    private static decimal Withheld(ISystemScope simulation, int year) =>
        Math.Round(
            simulation.Rules.GovernmentReservePercent * simulation.Allocation.AuctionableVolumeForYear(year),
            0,
            MidpointRounding.AwayFromZero);

    private static SystemTotals Totals(ISystemScope simulation, int from, int to)
    {
        Standing standing = new(simulation);
        MarketJournal journal = simulation.Journal;

        decimal forecastEmissions = 0m;
        decimal businessAsUsual = 0m;
        decimal allowancesSurrendered = 0m;
        decimal offsetsSurrendered = 0m;
        decimal offsetsFromOtherSystems = 0m;
        decimal banked = 0m;
        decimal forfeited = 0m;
        int penaltyCount = 0;
        decimal penaltyValue = 0m;
        decimal fineValue = 0m;
        decimal emissionsReduced = 0m;
        decimal cap = 0m;
        decimal freeAllocation = 0m;
        decimal offsetsIssued = 0m;

        for (int year = from; year <= to; year++)
        {
            cap += simulation.Allocation.CapForYear(year);
            freeAllocation += simulation.Allocation.FreeAllocationForYear(year);
            offsetsIssued += simulation.Allocation.OffsetSupplyForYear(year);

            foreach (Company company in simulation.Companies)
            {
                forecastEmissions += standing.Emissions(company, year);
                businessAsUsual += simulation.Allocation.BausEmissionsFor(company, year);
            }

            foreach (CompanyCompliance result in simulation.Compliance.Results.Where(result => result.Year == year))
            {
                allowancesSurrendered += result.AllowancesSurrendered;
                offsetsSurrendered += result.OffsetsSurrendered;
                offsetsFromOtherSystems += result.OffsetsFromOtherSystems;
                banked += result.Banked;
                forfeited += result.Forfeited;

                if (result.Shortfall > 0m)
                {
                    penaltyCount++;
                    penaltyValue += result.PenaltyCash;
                }
            }

            emissionsReduced += simulation.Units.Sum(unit => simulation.Abatements.ReductionsFor(unit, year));
        }

        foreach (Fine fine in simulation.Compliance.Fines.Where(fine => fine.Year >= from && fine.Year <= to))
        {
            fineValue += fine.Amount;
        }

        ImplementedAbatement[] projects =
        [
            .. simulation.Units
                .SelectMany(unit => simulation.Abatements.For(unit))
                .Where(project => project.ImplementedIn >= from && project.ImplementedIn <= to),
        ];

        // Every trade has two sides, so at system level what the fleet sold is what it bought;
        // the per-company figures are the ones that differ.
        decimal allowanceVolume = journal.Volume(from, to, kind: ProductKind.Allowance);
        decimal offsetVolume = journal.Volume(from, to, kind: ProductKind.Offset);

        return new SystemTotals(
            forecastEmissions,
            allowancesSurrendered,
            offsetsSurrendered,
            banked,
            forfeited,
            allowanceVolume - journal.Volume(from, to, TradeChannel.Auction),
            allowanceVolume - journal.Volume(from, to, TradeChannel.Auction),
            offsetVolume,
            offsetVolume,
            journal.Volume(from, to, TradeChannel.Auction),
            journal.Consideration(from, to, TradeChannel.Auction),
            journal.AveragePrice(from, to, kind: ProductKind.Allowance),
            journal.AveragePrice(from, to, kind: ProductKind.Offset),
            journal.AveragePrice(from, to, TradeChannel.Auction, ProductKind.Allowance),
            projects.Length,
            projects.Sum(project => project.Option.AnnualReduction),
            emissionsReduced,
            penaltyCount,
            penaltyValue,
            fineValue,
            cap,
            freeAllocation)
        {
            BusinessAsUsualEmissions = businessAsUsual,
            OffsetsIssued = offsetsIssued,
            OffsetsFromThisSystem = offsetsSurrendered - offsetsFromOtherSystems,
            OffsetsFromOtherSystems = offsetsFromOtherSystems,
            AverageOffsetPriceThisSystem = journal.AveragePrice(from, to, kind: ProductKind.Offset),
            AverageOffsetPriceOtherSystems = OtherSystemsAverage(simulation, from, to),
        };
    }

    /// <summary>
    /// What offsets sold for in the run's other systems over the same years, for the report's
    /// "other systems" row. A system with no offset trade to average contributes nothing rather than a
    /// zero, which would drag the figure down as though offsets had been given away.
    /// </summary>
    private static decimal OtherSystemsAverage(ISystemScope scope, int from, int to)
    {
        List<decimal> prices = [];

        foreach (ISystemScope other in scope.AllSystems.Where(candidate => !ReferenceEquals(candidate.TradingSystem, scope.TradingSystem)))
        {
            if (other.Journal.Volume(from, to, kind: ProductKind.Offset) > 0m)
            {
                prices.Add(other.Journal.AveragePrice(from, to, kind: ProductKind.Offset));
            }
        }

        return prices.Count == 0 ? 0m : prices.Average();
    }

    private static void RequireYear(ISystemScope simulation, int year)
    {
        if (year < 1 || year > simulation.Allocation.Years.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(year),
                year,
                $"This simulation runs for {simulation.Allocation.Years.Count} years.");
        }
    }
}

/// <summary>The report's figures, all in tonnes CO2e except the money ones.</summary>
public sealed record SystemTotals(
    decimal ForecastEmissions,
    decimal AllowancesSurrendered,
    decimal OffsetsSurrendered,
    decimal Banked,
    decimal Forfeited,
    decimal AllowancesSold,
    decimal AllowancesBought,
    decimal OffsetsSold,
    decimal OffsetsBought,
    decimal AuctionVolume,
    decimal AuctionRevenue,
    decimal AverageAllowancePrice,
    decimal AverageOffsetPrice,
    decimal AuctionAveragePrice,
    int AbatementsImplemented,
    decimal AbatementTonnes,
    decimal EmissionsReduced,
    int PenaltyCount,
    decimal PenaltyValue,
    decimal FineValue,
    decimal Cap,
    decimal FreeAllocation)
{
    /// <summary>
    /// What the fleet would emit with no abatement and no unit shut, beside
    /// <see cref="ForecastEmissions"/>, which is net of both and is what obligations are measured on.
    /// </summary>
    public decimal BusinessAsUsualEmissions { get; init; }

    /// <summary>Offsets the scenario's supply put into the players' hands with each year's allocation.</summary>
    public decimal OffsetsIssued { get; init; }

    /// <summary>Offsets surrendered this side of the run that this system issued (catalog `Offsets from This System`).</summary>
    public decimal OffsetsFromThisSystem { get; init; }

    /// <summary>Offsets surrendered this side of the run that another system issued (catalog `OffsetsFromOtherSystems`).</summary>
    public decimal OffsetsFromOtherSystems { get; init; }

    /// <summary>What this system's offsets sold for over the report's window.</summary>
    public decimal AverageOffsetPriceThisSystem { get; init; }

    /// <summary>What the other systems' offsets sold for over the same window; zero when none traded.</summary>
    public decimal AverageOffsetPriceOtherSystems { get; init; }

    /// <summary>What the cap leaves for the auctions, which is what the year's bidders can buy.</summary>
    public decimal AuctionableVolume => Cap - FreeAllocation;

    /// <summary>Nothing reported yet: the window a run that has not started is about.</summary>
    public static SystemTotals Empty { get; } = new(
        0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0, 0m, 0m, 0, 0m, 0m, 0m, 0m);
}
