using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Reporting;

namespace CarbonSim.Engine.Run;

/// <summary>
/// One played simulation, and the order of operations that plays it: the tick and the auctions it
/// closes, the bots' turn, the year close, the administrator's change of the collar, and the market
/// actions a player can take. The host drives a run through these verbs and broadcasts what they
/// return; the test loops call the same verbs, so a measured run and a played run are the same run
/// by construction. There are no threads and no locks here - the host's gate is the host's business -
/// and nothing outside this file needs the queues the feed is built from.
/// </summary>
/// <remarks>
/// A simulation may run several trading systems side by side. Each system keeps its own markets
/// (<see cref="SystemMarkets"/>), so an auction, an order book or an OTC desk belongs to exactly one
/// system and a company can only reach its own. The clock is the exercise's: every system's year has
/// the same sections, so one tick closes one auction per system.
/// </remarks>
public sealed class SimulationRun
{
    private readonly List<(ClockEvent Event, SystemMarkets? Markets)> _pendingNotices = [];
    private readonly Dictionary<(int SystemId, ClockEvent Event), Auction> _clearedSinceAnnounced = [];
    private readonly Dictionary<(int SystemId, Product Product), BookChange> _announcedBooks = [];
    private readonly Dictionary<TradingSystem, SystemMarkets> _bySystem;
    private readonly Dictionary<TradingSystem, long> _journalSeen = [];
    private readonly List<SystemMarkets> _markets;

    private (string State, int Year)? _announcedState;
    private (string State, int Year, int Auction, bool Open)? _announcedMarket;

    private SimulationRun(
        Simulation simulation,
        SimulationClock clock,
        IReadOnlyList<SystemMarkets> markets,
        SimulationBots? bots)
    {
        Simulation = simulation;
        Clock = clock;
        _markets = [.. markets];
        _bySystem = markets.ToDictionary(marketsFor => marketsFor.System);
        Bots = bots;

        foreach (SystemMarkets systemMarkets in _markets)
        {
            _journalSeen[systemMarkets.System] = 0L;
        }
    }

    public Simulation Simulation { get; }

    public SimulationClock Clock { get; }

    /// <summary>Every system's markets, in the order the systems are listed.</summary>
    public IReadOnlyList<SystemMarkets> Markets => _markets;

    /// <summary>The markets of one system.</summary>
    public SystemMarkets MarketsFor(TradingSystem system)
    {
        ArgumentNullException.ThrowIfNull(system);

        return _bySystem.TryGetValue(system, out SystemMarkets? markets)
            ? markets
            : throw new KeyNotFoundException("Trading system '" + system.Name + "' is not part of this run.");
    }

    /// <summary>The one system's exchange, for a run that plays a single system.</summary>
    public Exchange Exchange => Single().Exchange;

    /// <summary>The markets a system's bots may use, in the shape the fleet expects.</summary>
    private BotMarkets BotMarketsFor(TradingSystem system)
    {
        SystemMarkets markets = MarketsFor(system);

        return new BotMarkets(markets.Exchange, markets.Otc, markets.Auctions);
    }

    /// <summary>The one system's OTC desk, for a run that plays a single system.</summary>
    public OtcMarket Otc => Single().Otc;

    /// <summary>The one system's auctions, for a run that plays a single system.</summary>
    public AuctionSchedule Auctions => Single().Auctions;

    /// <summary>The bot fleet, or null for a run with nothing automated.</summary>
    public SimulationBots? Bots { get; private set; }

    /// <summary>
    /// A run ready to play: its own clock over the injected time, one set of markets per system, and
    /// the auctions each system's own settings lay out. The fleet is built by the caller, because who
    /// is automated is a decision the host makes (the administrator's AutoTrade switches).
    /// </summary>
    public static SimulationRun Create(Simulation simulation, TimeProvider timeProvider, SimulationBots? bots = null)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(timeProvider);

        return new SimulationRun(
            simulation,
            new SimulationClock(simulation, timeProvider),
            BuildMarkets(simulation),
            bots);
    }

    /// <summary>
    /// Puts a run back on the pieces a snapshot restored rather than fresh ones: a reload must not
    /// rebuild auctions (they would take their lots out of the government's reserve a second time)
    /// and must keep the clock's own position.
    /// </summary>
    public static SimulationRun Restore(
        Simulation simulation,
        SimulationClock clock,
        IReadOnlyList<SystemMarkets> markets,
        SimulationBots? bots)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(markets);

        return new SimulationRun(simulation, clock, markets, bots);
    }

    /// <summary>Fresh markets for every system of a simulation, in the order the systems are listed.</summary>
    public static IReadOnlyList<SystemMarkets> BuildMarkets(Simulation simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        return
        [
            .. simulation.Scopes.Select(scope => new SystemMarkets(
                scope,
                new Exchange(scope),
                new OtcMarket(scope),
                AuctionSchedule.Build(scope))),
        ];
    }

    /// <summary>
    /// Puts a single-system run back on markets the caller holds one at a time. A run with several
    /// systems is restored from its <see cref="SystemMarkets"/> list.
    /// </summary>
    public static SimulationRun Restore(
        Simulation simulation,
        SimulationClock clock,
        Exchange exchange,
        OtcMarket otc,
        AuctionSchedule auctions,
        SimulationBots? bots)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        if (simulation.Scopes.Count != 1)
        {
            throw new InvalidOperationException("This simulation runs " + simulation.Scopes.Count + " trading systems; restore it from its markets.");
        }

        return Restore(simulation, clock, [new SystemMarkets(simulation.Scopes[0], exchange, otc, auctions)], bots);
    }

    /// <summary>Swaps the fleet after the AutoTrade switches changed which units are automated.</summary>
    public void ReplaceBots(SimulationBots? bots) => Bots = bots;

    /// <summary>The run's one system's markets; a run with several systems has no single answer.</summary>
    private SystemMarkets Single() => _markets.Count == 1
        ? _markets[0]
        : throw new InvalidOperationException("This run plays " + _markets.Count + " trading systems; ask MarketsFor instead.");

    // ---- the year -------------------------------------------------------------------------------

    /// <summary>
    /// Begins year 1 and grants its free allocation. The allocation is granted here because nothing
    /// else in a run hands it out, and a year that has not been granted it is a year nobody can
    /// comply in.
    /// </summary>
    public RunResult Start()
    {
        Clock.Start();
        OpenYear();

        return Collect();
    }

    /// <summary>Opens the year after the last one and grants its free allocation.</summary>
    public RunResult BeginNextYear()
    {
        Clock.BeginNextYear();
        OpenYear();

        return Collect();
    }

    /// <summary>
    /// What every year begins with: its free allocation, and, where the exercise has a variation range,
    /// the year's actual emissions drawn around the forecast, so the players trade on the obligation the
    /// year end will measure. Every system is granted out of its own cap, in the order the systems are
    /// listed, so a one-system run draws exactly as it always did.
    /// </summary>
    private void OpenYear()
    {
        foreach (SystemMarkets markets in _markets)
        {
            ISystemScope scope = markets.Scope;

            scope.Ledger.GrantFreeAllocation(Simulation.CurrentYear);
            scope.Allocation.ApplyEmissionVariation(Simulation.CurrentYear, scope.Units, scope.Rules.EmissionVariationRange, Simulation.Random);
        }
    }

    /// <summary>Pauses the clock where it stands; the year does not move on.</summary>
    public RunResult Pause()
    {
        Clock.Pause();

        return Collect();
    }

    /// <summary>Lets a paused, paused-after-auction or halted run run again.</summary>
    public RunResult Resume()
    {
        Clock.Resume();

        return Collect();
    }

    /// <summary>Halts trading, warning the players first when a lead is given.</summary>
    public RunResult RequestHalt(TimeSpan? warnLead = null)
    {
        IReadOnlyList<ClockEvent> halt = Clock.RequestHalt(warnLead);
        // A halt stops the whole exercise, so its notices belong to no one system's markets.
        _pendingNotices.AddRange(halt.Select(notice => (notice, (SystemMarkets?)null)));
        CancelOnHalt(halt);

        return Collect();
    }

    /// <summary>Ends the simulation once its last year has been closed.</summary>
    public RunResult EndSimulation()
    {
        Clock.EndSimulation();

        return Collect();
    }

    /// <summary>
    /// Advances the run once: the clock moves, every auction it closed is cleared in its own system,
    /// and then the bots take their turn on the markets as they now stand. The order matters and is
    /// why this is one operation rather than three: a bot must quote against a book whose closed
    /// auction has already cleared, and a loop that cleared after the bots would trade a different run.
    /// </summary>
    public RunResult Advance()
    {
        List<BotAction> actions = [];

        // A pause after an auction that resumes itself does so here, so the tick that resumes it
        // also trades.
        Clock.ResumeIfDue();

        if (Clock.State == SimulationState.Running)
        {
            IReadOnlyList<ClockEvent> events = Clock.Advance();

            foreach (ClockEvent @event in events)
            {
                if (@event.Kind == ClockEventKind.AuctionClosed)
                {
                    foreach (SystemMarkets markets in _markets)
                    {
                        Auction auction = markets.Auctions.ForSection(@event.Year, @event.Auction);
                        auction.Clear();
                        _clearedSinceAnnounced[(markets.System.Id, @event)] = auction;
                    }
                }

                if (@event.Kind is ClockEventKind.AuctionOpened or ClockEventKind.AuctionEndingSoon or ClockEventKind.AuctionClosed
                    or ClockEventKind.TradingHaltWarned or ClockEventKind.TradingHalted)
                {
                    foreach (SystemMarkets markets in _markets)
                    {
                        _pendingNotices.Add((@event, markets));
                    }
                }
            }

            CancelOnHalt(events);
            actions.AddRange(Bots?.Act(Simulation, Clock, BotMarketsFor) ?? []);
        }

        return Collect(actions);
    }

    /// <summary>
    /// Closes the year: the clock ends it, the auction window that is still open is cleared first so
    /// the bids the room already committed are honoured rather than silently thrown away, any auction
    /// the year never reached is cleared empty, and then compliance is reconciled and the books are
    /// closed. Every system does this on its own schedule of lots and its own books. The clock has to
    /// have halted trading already, which is the administrator's step and not this one's.
    /// </summary>
    public RunResult EndYear()
    {
        Clock.EndYear();

        foreach (SystemMarkets markets in _markets)
        {
            Auction open = markets.Auctions.ForSection(Simulation.CurrentYear, Clock.CurrentAuction);

            if (!open.IsCleared && open.Bids.Count > 0)
            {
                open.Clear();

                ClockEvent closed = new(
                    ClockEventKind.AuctionClosed,
                    Simulation.CurrentYear,
                    Clock.CurrentAuction,
                    Clock.ElapsedInYear);

                _clearedSinceAnnounced[(markets.System.Id, closed)] = open;
                _pendingNotices.Add((closed, markets));
            }

            // A year halted early never reached its later windows. Their lots were drawn from the
            // government when the schedule was built, so clearing them (unbid) puts the volume back in
            // the reserve rather than leaving it in auctions that will never run.
            foreach (Auction unrun in markets.Auctions.Auctions.Where(auction => auction.Year == Simulation.CurrentYear && !auction.IsCleared))
            {
                unrun.Clear();
            }

            markets.Scope.Compliance.Reconcile(Simulation.CurrentYear);
            markets.Scope.Finance.CloseYear(Simulation.CurrentYear);
        }

        return Collect();
    }

    /// <summary>
    /// The administrator's change of the collar, for every system. The collar bounds the auctions only,
    /// so the exchange keeps trading in its own band around its own last trade; bids resting in an
    /// auction that the new collar cannot hold are released. The revision the run carries is what tells
    /// the bots the ground has moved, so the market re-quotes within a tick rather than at the next
    /// scheduled pass.
    /// </summary>
    public RunResult ChangeCollar(decimal? floor, decimal? ceiling)
    {
        CollarChange? change = null;

        foreach (SystemMarkets markets in _markets)
        {
            change = ChangeCollar(markets.System, floor, ceiling).Collar;
        }

        return Collect() with { Collar = change };
    }

    /// <summary>The administrator's change of one system's collar.</summary>
    public RunResult ChangeCollar(TradingSystem system, decimal? floor, decimal? ceiling)
    {
        SystemMarkets markets = MarketsFor(system);
        Parameters rules = markets.Scope.Rules;
        decimal oldFloor = rules.AuctionFloorPrice;
        decimal oldCeiling = rules.AuctionCeilingPrice;
        decimal newFloor = floor ?? oldFloor;
        decimal newCeiling = ceiling ?? oldCeiling;

        if (newFloor <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(floor), newFloor, "An auction floor has to be greater than zero.");
        }

        if (newCeiling <= newFloor)
        {
            throw new ArgumentOutOfRangeException(
                nameof(ceiling),
                newCeiling,
                "The ceiling (" + newCeiling + ") has to be above the floor (" + newFloor + ").");
        }

        rules.AuctionFloorPrice = newFloor;
        rules.AuctionCeilingPrice = newCeiling;
        Simulation.RulesRevision++;

        // The auction's own book follows the collar too: a bid the new band cannot hold comes off it,
        // with the money back to the company, so nothing is left resting that could not be cleared.
        List<ReleasedBid> releasedBids = [];

        foreach (Auction auction in markets.Auctions.Auctions.Where(auction => !auction.IsCleared))
        {
            releasedBids.AddRange(auction.ReleaseOutsideTheCollar().Select(bid => new ReleasedBid(auction.Year, auction.Sequence, bid)));
        }

        return Collect() with
        {
            Collar = new CollarChange(
                Simulation.CurrentYear,
                oldFloor,
                newFloor,
                oldCeiling,
                newCeiling,
                releasedBids),
        };
    }

    /// <summary>
    /// The trainer's end-of-year modifications to every system: the offset usage limit, the banking
    /// limit and the cash penalty per tonne; a null leaves that rule as it is.
    /// </summary>
    public RunResult ChangeComplianceRules(decimal? offsetUsageLimit, decimal? bankingLimit, decimal? penaltyPerTonne)
    {
        RunResult result = Collect();

        foreach (SystemMarkets markets in _markets)
        {
            result = ChangeComplianceRules(markets.System, offsetUsageLimit, bankingLimit, penaltyPerTonne);
        }

        return result;
    }

    /// <summary>
    /// The trainer's end-of-year modifications to one system: the offset usage limit, the banking limit
    /// and the cash penalty per tonne; a null leaves that rule as it is. Everything is checked before
    /// anything moves, and the next reconciliation reads the new figures. The revision moves so the bots
    /// re-plan against them.
    /// </summary>
    public RunResult ChangeComplianceRules(TradingSystem system, decimal? offsetUsageLimit, decimal? bankingLimit, decimal? penaltyPerTonne)
    {
        if (offsetUsageLimit is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetUsageLimit), offsetUsageLimit, "The offset usage limit is a share of the obligation, between 0 and 1.");
        }

        if (bankingLimit is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(bankingLimit), bankingLimit, "The banking limit is a share of the obligation, between 0 and 1.");
        }

        if (penaltyPerTonne is < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(penaltyPerTonne), penaltyPerTonne, "A penalty cannot be negative.");
        }

        Parameters rules = MarketsFor(system).Scope.Rules;
        rules.OffsetUsageLimit = offsetUsageLimit ?? rules.OffsetUsageLimit;
        rules.BankingLimit = bankingLimit ?? rules.BankingLimit;
        rules.PenaltyPerTonne = penaltyPerTonne ?? rules.PenaltyPerTonne;
        Simulation.RulesRevision++;

        return Collect();
    }

    /// <summary>
    /// The trainer's end-of-year modifications for the years not yet granted (K6), for every system.
    /// </summary>
    public RunResult ChangeFutureYears(FutureYearChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        RunResult result = Collect();

        foreach (SystemMarkets markets in _markets)
        {
            result = ChangeFutureYears(markets.System, change);
        }

        return result;
    }

    /// <summary>
    /// The trainer's end-of-year modifications for the years not yet granted (K6): a new cap for the
    /// first of them and a new yearly reduction from it, a new free share, a sector's growth band, and
    /// the offset supply scaled. The plan of those years is worked out again, the government's reserve
    /// follows the change in what each year has to auction, and those years' auctions are laid out
    /// again; what the auctions before them already sold forward stays sold. Everything is checked
    /// before anything moves, and the revision moves so the bots re-plan.
    /// </summary>
    public RunResult ChangeFutureYears(TradingSystem system, FutureYearChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        SystemMarkets markets = MarketsFor(system);
        ISystemScope scope = markets.Scope;
        Parameters rules = scope.Rules;
        AllocationPlan plan = scope.Allocation;

        if (change.Cap is <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.Cap, "A cap has to be greater than zero.");
        }

        if (change.AnnualCapReductionRate is < 0m or >= 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.AnnualCapReductionRate, "The cap reduction is a share of the cap, at least 0 and below 1.");
        }

        if (change.FreeAllocationShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.FreeAllocationShare, "The free share is a share of the cap, between 0 and 1.");
        }

        if (change.OffsetSupplyFactor is < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.OffsetSupplyFactor, "The offset supply cannot be scaled below zero.");
        }

        foreach (SectorBausGrowth growth in change.Growth)
        {
            if (scope.Sectors.All(sector => sector.Name != growth.Sector) || growth.MinAnnualRate <= -1m || growth.MinAnnualRate > growth.MaxAnnualRate)
            {
                throw new ArgumentOutOfRangeException(nameof(change), growth.Sector, "A growth band needs a sector of this exercise and a minimum above -100% and no higher than its maximum.");
            }
        }

        int fromYear = Simulation.CurrentYear + 1;

        if (Simulation.State == SimulationState.GameEnded || fromYear > rules.Years)
        {
            throw new InvalidOperationException("Every year of the simulation has been granted; there is no later year to change.");
        }

        IReadOnlyList<int> later = [.. plan.Years.Where(year => year >= fromYear)];

        if (change.Cap is not null || change.AnnualCapReductionRate is not null || change.FreeAllocationShare is not null)
        {
            // The new rules are tried on a copy first, so a change the auctions cannot honour moves nothing.
            Parameters next = rules with { };
            next.AnnualCapReductionRate = change.AnnualCapReductionRate ?? rules.AnnualCapReductionRate;

            if (change.FreeAllocationShare is { } share)
            {
                next.FreeAllocationShareByYear = [.. plan.Years.Select(year => year < fromYear ? rules.FreeAllocationShareFor(year) : share)];
            }

            decimal fromCap = change.Cap ?? plan.CapForYear(fromYear);
            Dictionary<int, decimal> volumes = later.ToDictionary(
                year => year,
                year =>
                {
                    decimal cap = AllocationPlan.CapOnPath(next, fromCap, fromYear, year);

                    return cap - AllocationPlan.FreeCakeFor(scope, next, year, cap);
                });
            IReadOnlyList<AuctionSchedule.PlannedAuction> lots = markets.Auctions.PlanFrom(fromYear, year => volumes[year]);
            Dictionary<int, decimal> before = later.ToDictionary(year => year, plan.AuctionableVolumeForYear);

            rules.AnnualCapReductionRate = next.AnnualCapReductionRate;
            rules.FreeAllocationShareByYear = next.FreeAllocationShareByYear;
            plan.LayOutYears(scope, fromYear, fromCap);

            foreach (int year in later)
            {
                scope.Government.Reissue(year, plan.AuctionableVolumeForYear(year) - before[year]);
            }

            markets.Auctions.Relay(fromYear, lots);
        }

        foreach (SectorBausGrowth growth in change.Growth)
        {
            rules.BausGrowthBySector = [.. rules.BausGrowthBySector.Select(band => band.Sector == growth.Sector ? growth : band)];

            // Drawn in unit id order from the run's stream, as the plan's first draw was.
            foreach (Unit unit in scope.Units.Where(unit => unit.Sector.Name == growth.Sector).OrderBy(unit => unit.Id))
            {
                plan.ChangeGrowth(unit, fromYear, Simulation.Random.NextDecimal(growth.MinAnnualRate, growth.MaxAnnualRate));
            }
        }

        if (change.OffsetSupplyFactor is { } factor)
        {
            plan.ScaleOffsetSupply(fromYear, factor);
        }

        Simulation.RulesRevision++;

        return Collect();
    }

    /// <summary>
    /// The trainer's "Set Simulation Clock": a stopped clock moved to another point of the live year.
    /// It stays stopped; the auction windows it was moved past close, and clear, when it next runs.
    /// </summary>
    public RunResult SetClock(TimeSpan elapsed)
    {
        Clock.SetElapsed(elapsed);

        return Collect();
    }

    /// <summary>
    /// The trainer's Add Abatement or Edit Abatement during the run: a project on a sector's menu, in
    /// place of the one with its code or as a new one, sized for every unit of the sector. It applies
    /// to what is bought from now on: a unit that has already bought the project keeps it on the terms
    /// it was bought on. Every unit is sized before anything moves, and the revision moves so the bots
    /// re-plan. A sector name that two systems share has to say which system it means.
    /// </summary>
    public RunResult SetAbatementOption(string sectorName, AbatementMenu entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        List<ISystemScope> owners = [.. _markets.Where(markets => markets.Scope.Sectors.Any(sector => sector.Name == sectorName)).Select(markets => markets.Scope)];

        if (owners.Count == 0)
        {
            throw new KeyNotFoundException("This simulation has no sector named '" + sectorName + "'.");
        }

        if (owners.Count > 1)
        {
            throw new InvalidOperationException("Sector '" + sectorName + "' belongs to more than one trading system; say which system the change is for.");
        }

        return SetAbatementOption(owners[0].TradingSystem, sectorName, entry);
    }

    /// <summary>The trainer's Add Abatement or Edit Abatement on one system's sector menu.</summary>
    public RunResult SetAbatementOption(TradingSystem system, string sectorName, AbatementMenu entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        ISystemScope scope = MarketsFor(system).Scope;
        Sector sector = scope.FindSector(sectorName);
        bool known = sector.AbatementMenu.Any(menu => menu.Code == entry.Code);
        List<Unit> units = [.. scope.Units.Where(unit => ReferenceEquals(unit.Sector, sector))];

        if (!known && units.Any(unit => unit.AbatementOptions.Any(option => option.Code == entry.Code)))
        {
            throw new ArgumentException("A unit of sector '" + sector.Name + "' already has its own project '" + entry.Code + "'.", nameof(entry));
        }

        List<(Unit Unit, AbatementOption Option)> sized =
        [
            .. units
                .Where(unit => !unit.AbatementOptions.Any(option => option.Code == entry.Code && scope.Abatements.HasImplemented(unit, option)))
                .Select(unit => (unit, entry.ForBaseline(unit.BaselineEmissions))),
        ];

        sector.SetAbatementMenu(entry);

        foreach ((Unit unit, AbatementOption option) in sized)
        {
            unit.SetAbatementOption(option);
        }

        Simulation.RulesRevision++;

        return Collect();
    }

    /// <summary>
    /// The trainer opening or closing a market, or the leaderboard, while the run is under way; a null
    /// leaves that switch as it is. A market that closes keeps nothing resting: its orders or offers
    /// are cancelled with what they had set aside handed back, as a halt does, because nobody could
    /// reach them to cancel them until it reopens. Every system is switched together.
    /// </summary>
    public RunResult SetMarketAccess(bool? exchange, bool? otc, bool? leaderboard)
    {
        foreach (SystemMarkets markets in _markets)
        {
            SetMarketAccess(markets, exchange, otc, leaderboard);
        }

        Simulation.RulesRevision++;

        return Collect();
    }

    /// <summary>The trainer opening or closing one system's markets.</summary>
    public RunResult SetMarketAccess(TradingSystem system, bool? exchange, bool? otc, bool? leaderboard)
    {
        SetMarketAccess(MarketsFor(system), exchange, otc, leaderboard);
        Simulation.RulesRevision++;

        return Collect();
    }

    private static void SetMarketAccess(SystemMarkets markets, bool? exchange, bool? otc, bool? leaderboard)
    {
        Parameters rules = markets.Scope.Rules;

        if (exchange is { } exchangeOpen)
        {
            if (rules.ExchangeAccess && !exchangeOpen)
            {
                markets.Exchange.CancelAll();
            }

            rules.ExchangeAccess = exchangeOpen;
        }

        if (otc is { } otcOpen)
        {
            if (rules.OtcAccess && !otcOpen)
            {
                markets.Otc.CancelPending();
            }

            rules.OtcAccess = otcOpen;
        }

        rules.LeaderboardVisible = leaderboard ?? rules.LeaderboardVisible;
    }

    /// <summary>
    /// A halt cancels every resting exchange order and every OTC offer still waiting for an answer,
    /// in every system, as the original does ("Cancelled - Trading halted"). Whatever they had set
    /// aside goes back to its owner, so the year end surrenders and banks on everything a company holds.
    /// </summary>
    private void CancelOnHalt(IReadOnlyList<ClockEvent> events)
    {
        if (events.Any(@event => @event.Kind == ClockEventKind.TradingHalted))
        {
            foreach (SystemMarkets markets in _markets)
            {
                markets.Exchange.CancelAll();
                markets.Otc.CancelPending();
            }
        }
    }

    // ---- the market seam ------------------------------------------------------------------------

    /// <summary>Places a sealed bid in the section whose window is open, in the unit's own system.</summary>
    public RunResult Bid(Unit unit, int vintage, decimal price, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(unit);

        SystemMarkets markets = MarketsFor(unit.System);

        TradingWindow.RequireAuctionOpen(Clock);
        markets.Auctions.ForSection(Simulation.CurrentYear, Clock.CurrentAuction).PlaceBid(unit, vintage, price, volume);

        return Collect();
    }

    /// <summary>Withdraws one of the company's bids from the auction whose window is open.</summary>
    public RunResult CancelBid(Company company, int bidId)
    {
        ArgumentNullException.ThrowIfNull(company);

        if (company.System is null)
        {
            throw new ArgumentException("The company is not part of a trading system.", nameof(company));
        }

        TradingWindow.RequireAuctionOpen(Clock);
        MarketsFor(company.System).Auctions.ForSection(Simulation.CurrentYear, Clock.CurrentAuction).CancelBid(company, bidId);

        return Collect();
    }

    /// <summary>
    /// Moves instruments from one of a company's units to another of its own units. The company's
    /// balances do not move; what changes is which unit's share of them a tonne is, and so what the
    /// unit shows it holds and what the year end draws out of it. Refused between units of two
    /// different companies, for more than the unit holds, and once the year has been settled.
    /// </summary>
    public RunResult TransferBetweenUnits(Unit from, Unit to, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        if (!ReferenceEquals(from.Company, to.Company))
        {
            throw new InvalidOperationException(
                $"A transfer moves instruments between one company's own units; '{from.Name}' belongs to "
                + $"'{from.Company.Name}' and '{to.Name}' to '{to.Company.Name}'.");
        }

        Company company = from.Company;
        TradingSystemScope scope = Simulation.ScopeOf(company);
        int year = Simulation.CurrentYear;

        if (year < 1)
        {
            throw new InvalidOperationException(
                "No year is under way, so there is no surrender for a unit's share to be measured against.");
        }

        if (scope.Compliance.For(company, year) is not null)
        {
            throw new InvalidOperationException(
                $"'{company.Name}' has already settled year {year}, so the holdings its units share cannot move.");
        }

        if (volume <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "A transfer must move more than nothing.");
        }

        Lots.RequireWholeTonnes(volume, nameof(volume));
        scope.Allotments.Move(from, to, product, volume);

        return Inspect();
    }

    /// <summary>Places an exchange order; the book refuses one outside a running year.</summary>
    public RunResult PlaceOrder(OrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        Order placed = MarketsFor(request.Unit.System).Exchange.Place(request);

        return Collect() with { Order = placed };
    }

    /// <summary>Withdraws an order, which is allowed in any state.</summary>
    public RunResult CancelOrder(Company company, long orderId)
    {
        ArgumentNullException.ThrowIfNull(company);

        Order cancelled = MarketsFor(company.System).Exchange.Cancel(company, orderId);

        return Collect() with { Order = cancelled };
    }

    /// <summary>Sends an OTC offer to a named unit; refused outside a running year.</summary>
    public RunResult SendOffer(Unit seller, Unit buyer, Product product, decimal price, decimal volume)
    {
        return SendOffer(seller, [buyer], product, price, volume);
    }

    /// <summary>Sends one offer to several partners; the first to accept takes it and the rest are missed.</summary>
    public RunResult SendOffer(Unit seller, IReadOnlyList<Unit> buyers, Product product, decimal price, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(seller);

        IReadOnlyList<OtcOffer> offers = MarketsFor(seller.System).Otc.Send(seller, buyers, product, price, volume);

        return Collect() with { Offer = offers[0] };
    }

    /// <summary>Answers an OTC offer: accepting needs a running year, turning it down does not.</summary>
    public RunResult AnswerOffer(Unit buyer, long offerId, bool accept)
    {
        ArgumentNullException.ThrowIfNull(buyer);

        OtcMarket otc = MarketsFor(buyer.System).Otc;
        OtcOffer offer = accept ? otc.Accept(buyer, offerId) : otc.Reject(buyer, offerId);

        return Collect() with { Offer = offer };
    }

    /// <summary>The seller withdraws an offer that has not been answered; allowed in any state.</summary>
    public RunResult WithdrawOffer(Unit seller, long offerId)
    {
        ArgumentNullException.ThrowIfNull(seller);

        OtcOffer offer = MarketsFor(seller.System).Otc.Cancel(seller, offerId);

        return Collect() with { Offer = offer };
    }

    /// <summary>
    /// What the feed owes, without changing the run. A host-only change - a chat message, a save -
    /// still owes the watchers whatever the last operation left unsaid, and this is how it asks.
    /// </summary>
    public RunResult Inspect() => Collect();

    // ---- what the feed owes ---------------------------------------------------------------------

    /// <summary>
    /// Everything that has become true since the last operation reported it: the notices the clock
    /// raised (with the figures the run had when they came due), the exchange fills that followed each
    /// system's journal cursor, the books whose top has moved, and the run's own state and market when
    /// they have changed. Called at the end of every verb, so no caller has to remember to drain anything.
    /// </summary>
    private RunResult Collect(IReadOnlyList<BotAction>? botActions = null)
    {
        List<RunNotice> notices = [];

        foreach ((ClockEvent notice, SystemMarkets? markets) in _pendingNotices)
        {
            int systemId = markets?.System.Id ?? 0;

            switch (notice.Kind)
            {
                case ClockEventKind.AuctionOpened:
                    notices.Add(new RunNotice(
                        notice.Kind,
                        notice.Year,
                        notice.Auction,
                        OfferedVolume: markets is null ? 0m : markets.Auctions.ForSection(notice.Year, notice.Auction).OfferedVolume)
                    {
                        SystemId = systemId,
                    });
                    break;

                case ClockEventKind.AuctionEndingSoon:
                    notices.Add(new RunNotice(notice.Kind, notice.Year, notice.Auction, TimeLeft: Clock.TimeToAuctionClose)
                    {
                        SystemId = systemId,
                    });
                    break;

                case ClockEventKind.AuctionClosed when markets is not null && _clearedSinceAnnounced.TryGetValue((systemId, notice), out Auction? cleared):
                    notices.Add(new RunNotice(notice.Kind, notice.Year, notice.Auction, Cleared: cleared)
                    {
                        SystemId = systemId,
                    });
                    break;

                case ClockEventKind.TradingHaltWarned:
                    notices.Add(new RunNotice(
                        notice.Kind, notice.Year, notice.Auction, TimeLeft: Clock.TimeToHalt ?? TimeSpan.Zero));
                    break;

                case ClockEventKind.TradingHalted:
                    notices.Add(new RunNotice(notice.Kind, notice.Year, notice.Auction));
                    break;
            }
        }

        _pendingNotices.Clear();
        _clearedSinceAnnounced.Clear();

        List<MarketTrade> fills = [];
        List<BookChange> books = [];

        foreach (SystemMarkets markets in _markets)
        {
            TradingSystem system = markets.System;
            IReadOnlyList<MarketTrade> trades = markets.Scope.Journal.Trades;
            long seen = _journalSeen[system];

            for (int index = (int)seen; index < trades.Count; index++)
            {
                if (trades[index].Channel == TradeChannel.Exchange)
                {
                    fills.Add(trades[index]);
                }
            }

            _journalSeen[system] = trades.Count;

            foreach (Product product in markets.Exchange.Products)
            {
                if (ChangedBook(system, product) is { } changed)
                {
                    books.Add(changed);
                }
            }
        }

        (string State, int Year) state = (Simulation.State.ToString(), Simulation.CurrentYear);
        (string State, int Year)? stateChange = null;

        if (_announcedState != state)
        {
            _announcedState = state;
            stateChange = state;
        }

        (string State, int Year, int Auction, bool Open) market =
            (Simulation.State.ToString(), Simulation.CurrentYear, Clock.CurrentAuction, Clock.IsAuctionOpen);
        (string State, int Year, int Auction, bool Open)? marketChange = null;

        if (_announcedMarket != market)
        {
            _announcedMarket = market;
            marketChange = market;
        }

        return new RunResult
        {
            BotActions = botActions ?? [],
            Notices = notices,
            Fills = fills,
            Books = books,
            State = stateChange,
            Market = marketChange,
        };
    }

    /// <summary>The book's summary if it has moved since it was last reported, otherwise null.</summary>
    private BookChange? ChangedBook(TradingSystem system, Product product)
    {
        OrderBook book = MarketsFor(system).Exchange.Book(product);
        BookChange current = new(product, book.BestBid, book.BestOffer, book.LastTradePrice)
        {
            SystemId = system.Id,
        };

        if (_announcedBooks.TryGetValue((system.Id, product), out BookChange? announced) && announced == current)
        {
            return null;
        }

        _announcedBooks[(system.Id, product)] = current;

        return current;
    }
}
