using CarbonSim.Engine.Domain;

namespace CarbonSim.Engine.Market;

/// <summary>Where a vintage has cleared: the lowest, the last, the highest and the plain average of its clearings.</summary>
public sealed record AuctionPriceSummary(decimal Low, decimal Cleared, decimal High, decimal Average);

/// <summary>
/// The year's auctions, laid out up front from the cap: each year's auctionable volume is
/// divided into as many lots as there are auctions that year, and the leftover tonnes go to
/// the year's last auction so nothing is lost to rounding. When forward sales are wanted, every
/// auction of a year also offers a slice of later vintages on the run's schedule of sales, as the
/// original's first auction of a year already sells next year's allowances alongside the current ones.
/// </summary>
public sealed class AuctionSchedule
{
    private readonly ISystemScope _simulation;
    private readonly List<Auction> _order;
    private readonly Dictionary<(int Year, int Sequence), Auction> _bySection;

    private AuctionSchedule(ISystemScope simulation, List<Auction> auctions)
    {
        _simulation = simulation;
        _order = auctions;
        _bySection = auctions.ToDictionary(auction => (auction.Year, auction.Sequence));

        foreach (Auction auction in auctions)
        {
            auction.Schedule = this;
        }
    }

    public IReadOnlyList<Auction> Auctions => _order;

    /// <summary>
    /// Rebuilds a schedule from auctions a snapshot already holds. The auctions are taken as
    /// they are rather than rebuilt through <see cref="Build"/>: building offers lots out of the
    /// government's reserve, and a restore puts the reserve back exactly as it was.
    /// </summary>
    internal static AuctionSchedule Restore(ISystemScope simulation, IReadOnlyList<Auction> auctions)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(auctions);

        return new AuctionSchedule(simulation, [.. auctions]);
    }

    /// <summary>
    /// Builds the whole run's auctions and offers their lots out of the government's issue. The
    /// forward share comes from the run's own settings (<see cref="Parameters.ForwardVintageShare"/>),
    /// which is the share of a later year's volume sold early across the previous year's auctions
    /// (0 = no forward sales). It is read rather than passed in so the host, the bots and every
    /// harness build the same schedule.
    /// </summary>
    public static AuctionSchedule Build(ISystemScope simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        Parameters parameters = simulation.Rules;
        decimal forwardVintageShare = parameters.ForwardVintageShare;

        if (forwardVintageShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(parameters.ForwardVintageShare),
                forwardVintageShare,
                "The forward vintage share is a fraction of a year's auctionable volume.");
        }

        simulation.Government.IssueAll();

        List<Auction> auctions =
        [
            .. LayOut(simulation, 1, simulation.Allocation.AuctionableVolumeForYear, [])
                .Select(planned => new Auction(simulation, planned.Year, planned.Sequence, planned.Lots)),
        ];

        return new AuctionSchedule(simulation, auctions);
    }

    /// <summary>
    /// The lots every auction from <paramref name="fromYear"/> on offers: a year's own vintage, less
    /// whatever earlier years already sold of it forward, and a slice of each later vintage on the run's
    /// schedule of sales. Refused when a year would be left with less than nothing of its own vintage.
    /// </summary>
    private static List<PlannedAuction> LayOut(
        ISystemScope simulation,
        int fromYear,
        Func<int, decimal> auctionable,
        Dictionary<int, decimal> soldForward)
    {
        Parameters parameters = simulation.Rules;
        IReadOnlyList<decimal> schedule = parameters.ForwardSchedule;
        int years = simulation.Allocation.Years.Count;
        List<PlannedAuction> planned = [];

        for (int year = fromYear; year <= years; year++)
        {
            decimal available = ScheduledVolume(parameters, auctionable(year)) - soldForward.GetValueOrDefault(year);

            if (available < 0m)
            {
                throw new InvalidOperationException(
                    $"Year {year} would have {-available} fewer allowances to auction than earlier auctions already offered forward.");
            }

            List<(int Vintage, decimal[] Slices)> forwards = [];

            for (int ahead = 1; ahead <= schedule.Count && year + ahead <= years; ahead++)
            {
                if (schedule[ahead - 1] <= 0m)
                {
                    continue;
                }

                decimal forward = Round(schedule[ahead - 1] * ScheduledVolume(parameters, auctionable(year + ahead)));
                soldForward[year + ahead] = soldForward.GetValueOrDefault(year + ahead) + forward;
                forwards.Add((year + ahead, SplitEvenly(forward, parameters.AuctionsPerYear)));
            }

            decimal[] lots = SplitEvenly(available, parameters.AuctionsPerYear);

            for (int sequence = 1; sequence <= parameters.AuctionsPerYear; sequence++)
            {
                List<AuctionLot> onOffer = [new AuctionLot(year, lots[sequence - 1], false)];

                foreach ((int vintage, decimal[] slices) in forwards)
                {
                    if (slices[sequence - 1] > 0m)
                    {
                        onOffer.Add(new AuctionLot(vintage, slices[sequence - 1], true));
                    }
                }

                planned.Add(new PlannedAuction(year, sequence, onOffer));
            }
        }

        return planned;
    }

    /// <summary>
    /// Works out the auctions of the years from <paramref name="fromYear"/> on for new auctionable
    /// volumes, without moving anything: what the auctions before that year already offered of the
    /// later vintages stays sold forward. Throws when the volumes cannot be honoured, so a caller can
    /// check a change before it makes it.
    /// </summary>
    internal IReadOnlyList<PlannedAuction> PlanFrom(int fromYear, Func<int, decimal> auctionable)
    {
        Dictionary<int, decimal> offeredForward = _order
            .Where(auction => auction.Year < fromYear)
            .SelectMany(auction => auction.Lots)
            .Where(lot => lot.Vintage >= fromYear)
            .GroupBy(lot => lot.Vintage)
            .ToDictionary(group => group.Key, group => group.Sum(lot => lot.Volume));

        return LayOut(_simulation, fromYear, auctionable, offeredForward);
    }

    /// <summary>Puts the planned lots into the auctions of the years from <paramref name="fromYear"/> on.</summary>
    internal void Relay(int fromYear, IReadOnlyList<PlannedAuction> planned)
    {
        ArgumentNullException.ThrowIfNull(planned);

        // Everything comes back before anything goes out, so a smaller year never finds the reserve
        // short while a later auction still holds the old lots.
        foreach (PlannedAuction auction in planned)
        {
            ForSection(auction.Year, auction.Sequence).TakeBack(fromYear);
        }

        foreach (PlannedAuction auction in planned)
        {
            ForSection(auction.Year, auction.Sequence).Offer(auction.Lots);
        }
    }

    /// <summary>
    /// Offers the government's reserve again once an auction has closed: the administrator's
    /// share of everything the government still holds, including the volume this auction could
    /// not sell, goes into the next auction that has not closed, oldest vintage first. With the
    /// share at zero this does nothing and the reserve stays where it was.
    /// </summary>
    internal void ReofferReserve(Auction closed)
    {
        ArgumentNullException.ThrowIfNull(closed);

        Parameters parameters = _simulation.Rules;
        decimal percent = parameters.GovernmentReserveToAuctionPercent;

        // The reserve is reviewed once a year, when the last auction of the year closes: its
        // share is offered in the next year's auctions. Doing it at every close instead would
        // push each auction's unsold volume straight into the next one and leave the whole run
        // permanently over-supplied, with no price ever above the floor.
        if (percent <= 0m || closed.Sequence != parameters.AuctionsPerYear)
        {
            return;
        }

        int index = _order.IndexOf(closed);
        Auction? target = index >= 0 && index + 1 < _order.Count ? _order[index + 1] : null;

        if (target is null || target.IsCleared)
        {
            return;
        }

        decimal eligible = 0m;

        for (int vintage = 1; vintage <= target.Year; vintage++)
        {
            eligible += _simulation.Government.Held(vintage);
        }

        decimal toOffer = Round(percent * eligible);

        for (int vintage = 1; vintage <= target.Year && toOffer > 0m; vintage++)
        {
            decimal take = Math.Min(toOffer, _simulation.Government.Held(vintage));

            if (take > 0m)
            {
                target.AddLot(vintage, take);
                toOffer -= take;
            }
        }
    }

    /// <summary>
    /// Where a vintage has cleared across the run, or null before it has sold anything. Each vintage
    /// clears on its own, and a lot that sold nothing has no price to count.
    /// </summary>
    public AuctionPriceSummary? PricesFor(int vintage)
    {
        List<decimal> prices =
        [
            .. _order
                .SelectMany(auction => auction.Results)
                .Where(result => result.Vintage == vintage && result.VolumeSold > 0m && result.ClearingPrice is not null)
                .Select(result => result.ClearingPrice!.Value),
        ];

        return prices.Count == 0 ? null : new AuctionPriceSummary(prices.Min(), prices[^1], prices.Max(), prices.Average());
    }

    public Auction ForSection(int year, int sequence)
    {
        return _bySection.TryGetValue((year, sequence), out Auction? auction)
            ? auction
            : throw new KeyNotFoundException($"There is no auction {sequence} in year {year}.");
    }

    /// <summary>Splits a volume into equal whole-tonne lots, the remainder going to the last lot.</summary>
    private static decimal[] SplitEvenly(decimal total, int parts)
    {
        decimal[] lots = new decimal[parts];
        decimal each = decimal.Floor(total / parts);

        for (int index = 0; index < parts; index++)
        {
            lots[index] = each;
        }

        lots[parts - 1] += total - (each * parts);

        return lots;
    }

    /// <summary>
    /// What a year's auctions offer between them: its auctionable volume less the share the administrator
    /// withholds for the government reserve (catalog `GovernmentReservePercent`). The withholding is taken
    /// in whole tonnes, so the remainder of the rounding stays on offer rather than vanishing.
    /// </summary>
    private static decimal ScheduledVolume(Parameters parameters, decimal auctionable) =>
        Math.Max(0m, auctionable - Round(parameters.GovernmentReservePercent * auctionable));

    private static decimal Round(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);

    /// <summary>One auction's lots as the schedule lays them out, before anything is offered.</summary>
    internal sealed record PlannedAuction(int Year, int Sequence, IReadOnlyList<AuctionLot> Lots);
}
