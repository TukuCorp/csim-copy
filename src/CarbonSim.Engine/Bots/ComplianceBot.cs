using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Randomness;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Bots;

/// <summary>
/// A cost-minimising compliance agent, built to the rules in the fidelity brief: it works out
/// what it is short, buys abatement while that is cheaper than the allowances it would
/// otherwise need, bids for part of the rest at auction, and works the secondary markets for
/// what it still needs or has too much of. It values offsets at a discount to allowances,
/// because they can only be used against a share of the obligation.
/// </summary>
/// <remarks>
/// A bot only ever acts when the host asks it to, taking the time from the clock: this way a
/// whole year can be played in a test without waiting. Its trigger times are drawn once from
/// the simulation's seeded stream, so two hundred bots do not all move on the same tick and the
/// same seed always produces the same run.
/// </remarks>
public sealed class ComplianceBot
{
    /// <summary>
    /// How wide a bot quotes around the price it expects: it bids this much below and offers this
    /// much above, so the book has two sides to it instead of a queue of orders all at one price.
    /// </summary>
    private const decimal QuoteSpread = 0.04m;

    /// <summary>
    /// How much of a later year's expected shortfall a bot covers forward, in the year's last
    /// auction: enough to take the edge off the next vintage's position without turning the fleet
    /// into a forward book (the E10 sweep in swarm-e10.md).
    /// </summary>
    private const decimal ForwardShare = 0.30m;

    /// <summary>
    /// What a tonne a vintage ahead is worth against the price a tonne costs today. The original's
    /// forward lots trade below the current vintage; the discount is also what keeps a bot from
    /// paying this year's price for cover it does not need yet.
    /// </summary>
    private const decimal ForwardPriceDiscount = 0.10m;

    private readonly Company _company;
    private readonly List<Unit> _units;
    private readonly BotSettings _settings;
    private readonly SimulationRandom _random;
    private readonly Dictionary<BotTrigger, decimal> _triggerAt;
    private readonly HashSet<(int Year, BotTrigger Trigger)> _done = [];
    private readonly HashSet<(int Year, int Section)> _bidIn = [];
    private decimal _expectedPrice;
    private int _seenRevision;

    /// <summary>
    /// This bot's own rung on the ladder, spread across the band by company so two hundred bots do
    /// not all quote the same two prices into a market that is meant to be read as a book.
    /// </summary>
    private decimal QuoteRung => (((_company.Id * 7) % 11) - 5) / 100m;

    internal ComplianceBot(
        Company company,
        IReadOnlyList<Unit> units,
        BotSettings settings,
        SimulationRandom random,
        decimal referencePrice)
        : this(
            company,
            units,
            settings,
            random,
            referencePrice,
            new Dictionary<BotTrigger, decimal>
            {
                // Fixed fractions of the year with a little jitter, drawn in one deterministic order.
                [BotTrigger.Abatement] = random.NextDecimal(0.01m, 0.04m),
                // Just after the year's first auction has cleared (its window opens with the year)
                // and still inside the first quarter: the bot invests and quotes on the price the
                // year has just set, and a room watching the exchange early in the year sees a market.
                [BotTrigger.Trade] = random.NextDecimal(0.12m, 0.20m),
                // And a second pass late in the year, when a bot stops quoting and starts dealing.
                [BotTrigger.TradeAgain] = random.NextDecimal(0.60m, 0.80m),
                // And once more after the year's last auction has closed (about 86% of the year with
                // four auctions), so a position the last auction left open, or a surplus nobody bid
                // for earlier, still meets the other side before the year end.
                [BotTrigger.FinalPass] = random.NextDecimal(0.88m, 0.96m),
            })
    {
    }

    /// <summary>
    /// Builds a bot with trigger times already in hand. Only a restore uses this: the times came
    /// out of the simulation's random stream, so re-drawing them on load would both move the
    /// stream on and change when every bot in the run acts.
    /// </summary>
    private ComplianceBot(
        Company company,
        IReadOnlyList<Unit> units,
        BotSettings settings,
        SimulationRandom random,
        decimal expectedPrice,
        Dictionary<BotTrigger, decimal> triggerAt)
    {
        _company = company;
        _units = [.. units];
        _settings = settings;
        _random = random;
        _expectedPrice = expectedPrice;
        _triggerAt = triggerAt;
    }

    public Company Company => _company;

    public IReadOnlyList<Unit> Units => _units;

    public BotSettings Settings => _settings;

    /// <summary>What the bot currently thinks an allowance is worth.</summary>
    public decimal ExpectedAllowancePrice => _expectedPrice;

    /// <summary>When in the year this bot acts, as a fraction of the year.</summary>
    public decimal TriggerTime(BotTrigger trigger) => _triggerAt[trigger];

    /// <summary>
    /// Everything the bot has decided and is waiting to do: the units it trades for, its
    /// trigger times, what it thinks an allowance is worth, which triggers it has already acted
    /// on this year and which auction sections it has already bid into. Without the last two, a
    /// restored bot would repeat this year's abatement and bid into the same auction twice.
    /// </summary>
    internal BotSnapshot ToSnapshot()
    {
        return new BotSnapshot(
            _company.Id,
            [.. _units.Select(unit => unit.Id)],
            new BotSettingsSnapshot(
                _settings.Difficulty,
                _settings.AbatementMargin,
                _settings.BidPriceNoise,
                _settings.BidVolumeFraction,
                _settings.OffsetDiscount,
                _settings.ReservationPriceFactor),
            _expectedPrice,
            [.. _triggerAt
                .OrderBy(pair => pair.Key)
                .Select(pair => new BotTriggerTimeSnapshot(pair.Key, pair.Value))],
            [.. _done
                .OrderBy(entry => entry.Year)
                .ThenBy(entry => entry.Trigger)
                .Select(entry => new BotTriggerDoneSnapshot(entry.Year, entry.Trigger))],
            [.. _bidIn
                .OrderBy(entry => entry.Year)
                .ThenBy(entry => entry.Section)
                .Select(entry => new BotSectionSnapshot(entry.Year, entry.Section))]);
    }

    /// <summary>Rebuilds a bot with the trigger times and progress a snapshot found it with.</summary>
    internal static ComplianceBot Restore(
        Company company,
        IReadOnlyList<Unit> units,
        SimulationRandom random,
        BotSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(snapshot);

        ComplianceBot bot = new(
            company,
            units,
            Rebuild(snapshot.Settings),
            random,
            snapshot.ExpectedPrice,
            snapshot.TriggerTimes.ToDictionary(time => time.Trigger, time => time.AtFractionOfYear));

        // A bot saved before the final pass existed has no time drawn for it, and drawing one now would
        // move the seeded stream; it takes the middle of the band instead.
        bot._triggerAt.TryAdd(BotTrigger.FinalPass, 0.92m);

        foreach (BotTriggerDoneSnapshot done in snapshot.Done)
        {
            bot._done.Add((done.Year, done.Trigger));
        }

        foreach (BotSectionSnapshot section in snapshot.BidIn)
        {
            bot._bidIn.Add((section.Year, section.Section));
        }

        return bot;
    }

    private static BotSettings Rebuild(BotSettingsSnapshot snapshot)
    {
        return new BotSettings(
            snapshot.Difficulty,
            snapshot.AbatementMargin,
            snapshot.BidPriceNoise,
            snapshot.BidVolumeFraction,
            snapshot.OffsetDiscount,
            snapshot.ReservationPriceFactor);
    }

    /// <summary>
    /// Gives the bot its turn. Whatever is due for the time the clock is showing gets done,
    /// once; anything the markets refuse is reported and skipped rather than thrown, so one
    /// bot's failed order cannot stop the run.
    /// </summary>
    public IReadOnlyList<BotAction> Act(ISystemScope simulation, SimulationClock clock, BotMarkets markets)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(markets);

        List<BotAction> actions = [];

        if (clock.State != SimulationState.Running || _units.Count == 0)
        {
            return actions;
        }

        int year = clock.CurrentYear;
        decimal elapsed = (decimal)clock.ElapsedInYear.TotalMinutes / (decimal)clock.YearLength.TotalMinutes;

        // A change to the rules is news every bot has to act on: one that hears it re-opens the
        // passes it has already used this year and takes the new collar into its price on the spot,
        // so a floor or ceiling moved by the regulator reaches the book inside the same month.
        if (simulation.RulesRevision != _seenRevision)
        {
            _seenRevision = simulation.RulesRevision;
            _done.Remove((year, BotTrigger.Trade));
            _done.Remove((year, BotTrigger.TradeAgain));

            Parameters shocked = simulation.Rules;

            _expectedPrice = Math.Clamp(_expectedPrice, shocked.AuctionFloorPrice, shocked.AuctionCeilingPrice);
        }

        LearnPrices(simulation, year);

        if (Due(year, BotTrigger.Abatement, elapsed))
        {
            Abate(simulation, year, actions);
        }

        if (clock.IsAuctionOpen && _bidIn.Add((year, clock.CurrentAuction)))
        {
            Bid(simulation, year, clock.CurrentAuction, markets, actions);
        }

        if (Due(year, BotTrigger.Trade, elapsed))
        {
            // The first auctions of the year have cleared by now, so the bot re-reads the
            // market before it invests: a price that has climbed makes the longer-payback
            // abatement worth building before the year is out.
            Abate(simulation, year, actions);
            Quote(simulation, year, markets, actions);
        }

        if (Due(year, BotTrigger.TradeAgain, elapsed))
        {
            Settle(simulation, year, markets, actions, lastChance: false);
        }

        if (Due(year, BotTrigger.FinalPass, elapsed))
        {
            Settle(simulation, year, markets, actions, lastChance: true);
        }

        return actions;
    }

    private bool Due(int year, BotTrigger trigger, decimal elapsed)
    {
        return elapsed >= _triggerAt[trigger] && _done.Add((year, trigger));
    }

    /// <summary>Learns from whatever the market has most recently shown.</summary>
    private void LearnPrices(ISystemScope simulation, int year)
    {
        MarketTrade? lastAuction = simulation.Journal
            .Between(1, year, TradeChannel.Auction, ProductKind.Allowance)
            .LastOrDefault();

        MarketTrade? lastTrade = simulation.Journal
            .Between(1, year, kind: ProductKind.Allowance)
            .Where(trade => trade.Channel != TradeChannel.Auction)
            .LastOrDefault();

        // The last clearing of any kind, not a blend: an expected price pulled towards the day's
        // auction clearing makes every bot hold out for a higher price, and a fleet that holds out
        // ends the year short. The late pass is where the two venues are brought together, because
        // that is where a bot that still needs tonnes pays the price it can see.
        if (lastAuction is not null)
        {
            _expectedPrice = lastAuction.Price;
        }
        else if (lastTrade is not null)
        {
            _expectedPrice = lastTrade.Price;
        }

        // The ceiling is the regulator's word on the most a tonne may cost, so it caps the
        // estimate. The floor does not: the exchange may trade below it (rule L8), and the
        // estimate follows what the market just paid. The auction itself still refuses bids
        // outside the collar.
        Parameters parameters = simulation.Rules;

        _expectedPrice = Math.Min(_expectedPrice, parameters.AuctionCeilingPrice);
    }

    private void Abate(ISystemScope simulation, int year, List<BotAction> actions)
    {
        decimal reservation = _expectedPrice * _settings.AbatementMargin;
        int remainingYears = simulation.Allocation.Years.Count - year + 1;
        decimal shareOfYear = Math.Clamp((decimal)(simulation.YearOffset / simulation.Rules.YearLength), 0m, 1m);
        // A company that already holds what it owes has no tonne for a costly project to replace;
        // building one would only leave it with an allowance to sell before the year end. Assumption:
        // the original's AI abates what it owes (FAQ #8, it acts rationally), and keeps building a
        // project that pays for itself however long it is. This is what keeps the profitable
        // outliers the lecture's leaderboard shows from disappearing under the gross-cost basis.
        bool covered = Shortfall(simulation, year) <= 0m;

        foreach (Unit unit in _units)
        {
            foreach (AbatementOption option in unit.AbatementOptions.OrderBy(option => option.NetCostPerTonne))
            {
                // What a tonne costs the company by this route: the project's own cost per tonne
                // over its service life, which is the figure the scenario prices the menu with.
                // Amortising it over only the years left in the run instead is what stopped every
                // bot from ever touching the mid-priced half of its menu: a project that was worth
                // building at 180 a tonne looked like 900 when two years were left to play, so the
                // fleet paid 240 at auction and accepted penalties rather than abate.
                decimal costPerTonne = option.NetCostPerTonne;

                // A project that only starts operating after the last year never cuts a tonne
                // (FAQ #4): the build runs from now, so it has to finish inside the years left.
                if (simulation.Abatements.HasImplemented(unit, option)
                    || costPerTonne >= reservation
                    || (covered && costPerTonne >= 0m)
                    || shareOfYear + option.ImplementationYears >= remainingYears)
                {
                    continue;
                }

                if (!simulation.Cash.CanAfford(_company, option.UpfrontCost))
                {
                    continue;
                }

                try
                {
                    simulation.Abatements.Implement(unit, option, year);
                    actions.Add(new BotAction(_company.Name, year, BotTrigger.Abatement, $"implemented {option.Code} at {option.NetCostPerTonne} per tonne"));
                }
                catch (InvalidOperationException exception)
                {
                    actions.Add(new BotAction(_company.Name, year, BotTrigger.Abatement, $"could not implement {option.Code}: {exception.Message}"));
                }
            }
        }
    }

    private void Bid(ISystemScope simulation, int year, int section, BotMarkets markets, List<BotAction> actions)
    {
        Parameters parameters = simulation.Rules;
        Auction auction = markets.Schedule.ForSection(year, section);
        decimal shortfall = Shortfall(simulation, year);

        if (shortfall <= 0m)
        {
            return;
        }

        // Spread the year's need over the auctions that are left, so no single auction is bid
        // up against a supply that is only a slice of the year's.
        int sectionsLeft = parameters.AuctionsPerYear - section + 1;
        decimal noise = _random.NextDecimal(-_settings.BidPriceNoise, _settings.BidPriceNoise);
        decimal price = Clamp(
            WillingnessToPay(simulation, parameters, shortfall) * (1m + noise),
            parameters.AuctionFloorPrice,
            parameters.AuctionCeilingPrice);
        // The year's last auction is the last sure way to cover the position, so whatever is still
        // short is bid for in full there rather than a share of it: a bot that holds back a tenth at
        // the last chance pays the penalty on it.
        decimal wanted = sectionsLeft == 1 ? shortfall : shortfall * _settings.BidVolumeFraction / sectionsLeft;

        // An auction can hold more than one lot: the year's own vintage, volume offered again after
        // an earlier auction could not sell it, and forward vintages. The position is split across
        // the lots the compliance year can actually surrender, so a bot never bids for the same
        // tonnes twice.
        AuctionLot[] current = [.. auction.Lots.Where(lot => lot.Vintage <= year)];

        // One whole-tonne need is split across the lots, with the leftover tonnes going to the first
        // lots, so the split never invents or loses a tonne (Lot Size).
        decimal whole = Math.Ceiling(wanted);
        decimal each = current.Length == 0 ? 0m : Math.Floor(whole / current.Length);
        decimal leftover = whole - (each * current.Length);

        for (int index = 0; index < current.Length; index++)
        {
            PlaceBid(simulation, auction, current[index], price, each + (index < leftover ? 1m : 0m), actions, year, "position");
        }

        // The last auction of the year is the last sure chance to cover this year, so whatever
        // cash is left behind that bid also takes a position in the forward lots on offer. Earlier
        // in the year it does not: cash spent on cover the later year may not need is cash the bot
        // cannot bid with now, and a fleet that buys forward in every section clears the forward
        // lots hot and collapses the following year's price (E10 sweep, swarm-e10.md).
        if (sectionsLeft == 1)
        {
            BidForward(simulation, year, auction, price, actions);
        }
    }

    /// <summary>
    /// Takes part of a later year's expected shortfall in this auction's forward lots, at a
    /// discount to what a tonne costs today. What the bot already holds of that vintage, including
    /// cover bought in an earlier year, is already out of the expected shortfall, so cover is never
    /// bought twice. The bid is placed after this year's, and the cash ledger trims it to what is
    /// still affordable.
    /// </summary>
    private void BidForward(
        ISystemScope simulation,
        int year,
        Auction auction,
        decimal price,
        List<BotAction> actions)
    {
        Standing standing = new(simulation);
        int years = simulation.Allocation.Years.Count;
        decimal forwardPrice = Clamp(
            price * (1m - ForwardPriceDiscount),
            simulation.Rules.AuctionFloorPrice,
            simulation.Rules.AuctionCeilingPrice);

        foreach (AuctionLot lot in auction.Lots)
        {
            if (lot.Vintage <= year || lot.Vintage > years)
            {
                continue;
            }

            decimal wanted = standing.Shortfall(_company, lot.Vintage) * ForwardShare;

            if (wanted <= 0m)
            {
                continue;
            }

            PlaceBid(simulation, auction, lot, forwardPrice, wanted, actions, year, $"forward vintage {lot.Vintage}");
        }
    }

    /// <summary>Places one bid if it is worth placing and the company can afford it.</summary>
    private void PlaceBid(
        ISystemScope simulation,
        Auction auction,
        AuctionLot lot,
        decimal price,
        decimal volume,
        List<BotAction> actions,
        int year,
        string what)
    {
        if (volume <= 0m)
        {
            return;
        }

        decimal affordable = simulation.Cash.Available(_company) + simulation.Cash.CreditLimit(_company);
        // Tonnes are whole in this market, and a whole-tonne bid keeps the price times volume,
        // and so the cash set aside for it, exact to the cent. The need is rounded up, so a part
        // tonne short is bid for rather than left to the penalty; what cash allows is rounded down.
        decimal bidVolume = Math.Min(Math.Ceiling(volume), Math.Floor(affordable / price));

        if (bidVolume <= 0m)
        {
            return;
        }

        try
        {
            auction.PlaceBid(_units[0], lot.Vintage, price, bidVolume);
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Auction, $"bid {bidVolume} at {price} ({what})"));
        }
        catch (ArgumentException exception)
        {
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Auction, $"bid refused: {exception.Message}"));
        }
        catch (InvalidOperationException exception)
        {
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Auction, $"bid refused: {exception.Message}"));
        }
    }

    /// <summary>
    /// Puts the bot's quotes on the exchange: it bids below the price it expects and offers above
    /// it, so the book carries both sides, and it offers any offset it cannot use at what an
    /// offset is worth to it. Nothing here has to trade today: the late pass re-quotes.
    /// </summary>
    private void Quote(ISystemScope simulation, int year, BotMarkets markets, List<BotAction> actions)
    {
        Parameters parameters = simulation.Rules;
        decimal shortfall = Shortfall(simulation, year);
        decimal offsetValue = OffsetValue(markets, year);
        decimal pricingOffsetEstimate = simulation.Allocation.BausEmissionsFor(_company, year) * parameters.OffsetUsageLimit;
        decimal offsetsHeld = simulation.Ledger.Held(_company, Product.Offset);
        decimal bid = _expectedPrice * _settings.ReservationPriceFactor * (1m - QuoteSpread + QuoteRung);
        decimal ask = _expectedPrice * _settings.ReservationPriceFactor * (1m + QuoteSpread + QuoteRung);

        // A quarter of any unusable offset is offered now and the rest later in the year, so the
        // surplus dribbles out across the year rather than all of it landing at one price. The
        // rest is not offered twice: an offer escrows the offsets it names, so the later pass can
        // only reach what is still available.
        if (offsetsHeld > pricingOffsetEstimate)
        {
            Sell(
                markets,
                Product.Offset,
                (offsetsHeld - pricingOffsetEstimate) / 4m,
                offsetValue,
                actions,
                year,
                "surplus offsets");
        }

        if (shortfall <= 0m)
        {
            // Long: offer what cannot be banked.
            decimal surplus = Surplus(simulation, year);

            if (surplus > 0m)
            {
                // In the last year a tonne kept past the year end is worth nothing (FAQ #14), so the
                // surplus is priced to sell: into the best bid where one is showing, otherwise on the
                // buyers' side of the bot's own band rather than above it.
                decimal price = LastYear(simulation, year)
                    ? markets.Exchange.Book(Product.Allowance(year)).BestBid ?? bid
                    : ask;

                Sell(markets, Product.Allowance(year), surplus, price, actions, year, "surplus allowances");
            }

            return;
        }

        // A re-opened quoting pass (a rule shock re-arms it) must not bid for the same
        // offsets twice: the bot's own earlier bid still resting on the book already covers
        // part of the need. Assumption: only the bot's own resting buys count, not the
        // market's, since another company's orders are not cover it can surrender (rule L6).
        decimal restingOffsetBuys = markets.Exchange.Book(Product.Offset).OpenOrders
            .Where(order => ReferenceEquals(order.Company, _company) && order.Side == OrderSide.Buy)
            .Sum(order => order.Remaining);
        decimal offsetsWanted = Math.Min(shortfall, Math.Max(0m, pricingOffsetEstimate - offsetsHeld - restingOffsetBuys));

        if (offsetsWanted > 0m)
        {
            Buy(markets, Product.Offset, offsetsWanted, offsetValue, actions, year, "offsets");
        }

        Buy(markets, Product.Allowance(year), shortfall - offsetsWanted, bid, actions, year, "allowances");
    }

    /// <summary>
    /// Late in the year the bot stops waiting for its own price: it takes its resting quotes off
    /// the book and re-quotes at prices that trade - a short bot up to what the tonne is worth to
    /// it, a long one at the best bid it can see. This is what turns a book of two-sided quotes
    /// into trades; without it every buyer waits for every seller and nothing ever changes hands.
    /// </summary>
    private void Settle(ISystemScope simulation, int year, BotMarkets markets, List<BotAction> actions, bool lastChance)
    {
        Parameters parameters = simulation.Rules;
        Product allowance = Product.Allowance(year);
        decimal shortfall = Shortfall(simulation, year);
        decimal offsetsHeld = simulation.Ledger.Held(_company, Product.Offset);
        decimal pricingOffsetEstimate = simulation.Allocation.BausEmissionsFor(_company, year) * parameters.OffsetUsageLimit;

        if (shortfall <= 0m)
        {
            // Long: the tonnes it cannot bank are worth nothing after the year end, so where a buyer
            // has shown a bid it meets it. Where none has, the offer it made early in the year stays
            // exactly where it is: pulling it would leave the market with nothing to buy at all.
            decimal surplus = Surplus(simulation, year);
            OrderBook book = markets.Exchange.Book(allowance);

            if (surplus > 0m && book.BestBid is { } bestBid)
            {
                CancelQuotes(markets, allowance, actions, year);
                Sell(markets, allowance, surplus, bestBid, actions, year, "what it cannot bank");
            }
            else if (surplus > 0m)
            {
                // Nobody is bidding. The surplus is what the bot has decided not to keep, so late in the
                // year its offer comes down to the price the bot itself would pay for a tonne, where a
                // short company can meet it, rather than resting above the market to the year end.
                CancelQuotes(markets, allowance, actions, year);
                Sell(
                    markets,
                    allowance,
                    surplus,
                    _expectedPrice * _settings.ReservationPriceFactor * (1m - QuoteSpread + QuoteRung),
                    actions,
                    year,
                    "what it cannot use");
            }

            // Surplus offsets are worth more sold than kept, because only a share of them can be
            // used, and they go at the discount the bot itself puts on an offset - the price
            // another company with room under its own limit is willing to pay.
            if (offsetsHeld > pricingOffsetEstimate)
            {
                Sell(
                    markets,
                    Product.Offset,
                    offsetsHeld - pricingOffsetEstimate,
                    OffsetValue(markets, year),
                    actions,
                    year,
                    "surplus offsets");
            }

            return;
        }

        // Short: the quote it made early in the year was deliberately below the market, so it comes
        // off the book and the bot pays up for what it still needs, up to what a tonne is worth to
        // the last of its position and never above the collar.
        CancelQuotes(markets, allowance, actions, year);

        // The offset bid from the early pass comes off too, or the one below would sit beside it and
        // the bot would end up bidding for twice the offsets it can surrender.
        CancelQuotes(markets, Product.Offset, actions, year, OrderSide.Buy);

        // On the last pass of the year there is nothing left to wait for: an offset bid nobody has met
        // would leave that part of the position to the penalty, so the whole of it goes to allowances.
        decimal offsetsWanted = lastChance ? 0m : Math.Min(shortfall, Math.Max(0m, pricingOffsetEstimate - offsetsHeld));

        if (offsetsWanted > 0m)
        {
            Buy(markets, Product.Offset, offsetsWanted, OffsetValue(markets, year), actions, year, "offsets");
        }

        decimal limit = Math.Min(WillingnessToPay(simulation, parameters, shortfall), parameters.AuctionCeilingPrice);

        Buy(markets, allowance, shortfall - offsetsWanted, limit, actions, year, "the rest of its position");
    }

    /// <summary>
    /// What an offset is worth to the bot: the price it could buy the allowance the offset would
    /// stand in for, less its discount for an instrument it may use only up to the limit. That is the
    /// exchange's own price for the year's vintage once it has traded, because that is where the
    /// substitute can be bought today; the last auction clearing only until then.
    /// </summary>
    private decimal OffsetValue(BotMarkets markets, int year)
    {
        OrderBook current = markets.Exchange.Book(Product.Allowance(year));
        decimal allowance = current.HasTraded ? Math.Min(current.LastTradePrice, _expectedPrice) : _expectedPrice;

        return allowance * (1m - _settings.OffsetDiscount);
    }

    /// <summary>Takes this company's own resting orders for a product off the book, one side or both.</summary>
    private void CancelQuotes(BotMarkets markets, Product product, List<BotAction> actions, int year, OrderSide? side = null)
    {
        foreach (Order order in markets.Exchange.Book(product).OpenOrders
            .Where(order => ReferenceEquals(order.Company, _company) && (side is null || order.Side == side))
            .ToList())
        {
            try
            {
                markets.Exchange.Cancel(_company, order.Id);
            }
            catch (InvalidOperationException exception)
            {
                actions.Add(new BotAction(_company.Name, year, BotTrigger.TradeAgain, $"could not pull order {order.Id}: {exception.Message}"));
            }
        }
    }

    private void Buy(BotMarkets markets, Product product, decimal volume, decimal limitPrice, List<BotAction> actions, int year, string what)
    {
        OrderBook book = markets.Exchange.Book(product);
        decimal price = book.FitToBand(limitPrice);
        decimal affordable = markets.Exchange.CashOf(_company) / price;
        // The need is rounded up to the next tonne and the cash limit down, so a part-tonne need is
        // covered without ever asking for more than the money set aside can pay for (Lot Size).
        decimal wanted = Math.Min(Math.Ceiling(volume), Math.Floor(affordable));

        if (wanted <= 0m)
        {
            return;
        }

        try
        {
            // A limit order is good until cancelled, so it can rest and wait for a seller.
            Order order = markets.Exchange.Place(new OrderRequest(_units[0], product, OrderSide.Buy, OrderKind.Limit, wanted, price));
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"bid {wanted} {what} at {price}, {order.FilledVolume} filled"));
        }
        catch (InvalidOperationException exception)
        {
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"could not buy {what}: {exception.Message}"));
        }
        catch (ArgumentException exception)
        {
            // FitToBand already lands the price on a whole cent inside the band, so a refusal here
            // is not the rounding slip past an edge that used to sit under this catch; the book
            // turned the order down for some other reason. The bot notes it and moves on.
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"could not buy {what}: {exception.Message}"));
        }
    }

    private void Sell(BotMarkets markets, Product product, decimal volume, decimal limitPrice, List<BotAction> actions, int year, string what)
    {
        OrderBook book = markets.Exchange.Book(product);
        decimal price = book.FitToBand(limitPrice);
        // Offered tonnes are whole and come out of what the company holds; a part-tonne surplus is
        // left where it is rather than offered (Lot Size).
        decimal wanted = Math.Min(Math.Floor(volume), Math.Floor(markets.Exchange.HoldingsOf(_company, product)));

        if (wanted <= 0m)
        {
            return;
        }

        try
        {
            Order order = markets.Exchange.Place(new OrderRequest(_units[0], product, OrderSide.Sell, OrderKind.Limit, wanted, price));
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"offered {wanted} {what} at {price}, {order.FilledVolume} filled"));
        }
        catch (InvalidOperationException exception)
        {
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"could not sell {what}: {exception.Message}"));
        }
        catch (ArgumentException exception)
        {
            actions.Add(new BotAction(_company.Name, year, BotTrigger.Trade, $"could not sell {what}: {exception.Message}"));
        }
    }

    /// <summary>What the company still has to find this year, after what it already holds.</summary>
    public decimal Shortfall(ISystemScope simulation, int year)
    {
        return new Standing(simulation).Shortfall(_company, year);
    }

    /// <summary>
    /// The allowances a long bot offers. Before the last year it keeps a business-as-usual year's
    /// worth, the banking it can still use; in the last year a banked tonne is never used (FAQ #14),
    /// so it keeps only what its obligation needs, offsets counted, and offers the rest.
    /// </summary>
    private decimal Surplus(ISystemScope simulation, int year)
    {
        decimal held = HeldAllowances(simulation, year);

        if (year >= simulation.Allocation.Years.Count)
        {
            // The position is long positive, escrowed tonnes counted, so what is already on offer
            // stays part of the surplus rather than being offered twice.
            return Math.Clamp(new Standing(simulation).Position(_company, year), 0m, held);
        }

        return held - Math.Round(
            simulation.Allocation.BausEmissionsFor(_company, year) * simulation.Rules.BankingLimit,
            0,
            MidpointRounding.AwayFromZero);
    }

    private static bool LastYear(ISystemScope simulation, int year) => year >= simulation.Allocation.Years.Count;

    private decimal HeldAllowances(ISystemScope simulation, int year)
    {
        return new Standing(simulation).HeldAllowances(_company, year);
    }

    /// <summary>
    /// The most this bot will pay for a tonne it has to find, which is what the marginal tonne
    /// of its position costs to cover: walk the abatement it has left cheapest first, and take
    /// the cost of the project that would take it the last of the way. If even all of it is not
    /// enough, the tonne is worth the cash penalty and no more. Bidding this way means the fleet
    /// competes up the marginal abatement cost curve as the cap tightens, rather than sitting at
    /// the floor.
    /// </summary>
    private decimal WillingnessToPay(ISystemScope simulation, Parameters parameters, decimal shortfall)
    {
        decimal covered = 0m;

        foreach (AbatementOption option in RemainingAbatement(simulation))
        {
            covered += option.AnnualReduction;

            if (covered >= shortfall)
            {
                return option.NetCostPerTonne;
            }
        }

        return simulation.Compliance.PenaltyRate(simulation.CurrentYear);
    }

    /// <summary>The abatement this bot could still build, cheapest net cost per tonne first.</summary>
    private IEnumerable<AbatementOption> RemainingAbatement(ISystemScope simulation)
    {
        return _units
            .SelectMany(unit => unit.AbatementOptions.Where(option => !simulation.Abatements.HasImplemented(unit, option)))
            .OrderBy(option => option.NetCostPerTonne);
    }

    private static decimal Clamp(decimal value, decimal min, decimal max) =>
        value < min ? min : value > max ? max : Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
