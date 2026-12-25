using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Run;

namespace CarbonSim.Engine.Snapshot;

/// <summary>
/// A snapshot put back into a live object graph: the simulation and the things a host holds
/// beside it. The pieces are returned together because they only mean anything together - a
/// clock restored against a different simulation, or an exchange holding orders for units that
/// are not in the graph, would each be a different run.
/// </summary>
public sealed record RestoredSimulation(
    Simulation Simulation,
    SimulationClock Clock,
    IReadOnlyList<SystemMarkets> Markets,
    SimulationBots? Bots)
{
    /// <summary>The one system's exchange, for a host that restored a single-system run.</summary>
    public Exchange Exchange => One().Exchange;

    /// <summary>The one system's OTC desk, for a host that restored a single-system run.</summary>
    public OtcMarket Otc => One().Otc;

    /// <summary>The one system's auctions, for a host that restored a single-system run.</summary>
    public AuctionSchedule Auctions => One().Auctions;

    private SystemMarkets One() => Markets.Count == 1
        ? Markets[0]
        : throw new InvalidOperationException("This run restored " + Markets.Count + " trading systems; read them from Markets.");
}

/// <summary>
/// The snapshot boundary. <see cref="Capture"/> takes a run as it stands and
/// <see cref="Restore"/> builds a fresh graph from it, so a host can save a training exercise
/// and pick it up later without the engine ever knowing where it was written.
/// </summary>
/// <remarks>
/// Restoring does not replay the run. Balances, sequences and results are put back as they
/// were, and everything the run ever drew from the simulation's random stream is carried in the
/// snapshot rather than drawn again, including the stream's position - so the first draw after
/// a restore is the draw the original would have made. Restoring into a running simulation is
/// therefore the same run, not a run that happens to have reached the same numbers.
/// </remarks>
public static class SimulationSnapshots
{
    /// <summary>
    /// Takes everything a run needs to be rebuilt, exactly as it stands. The markets and the
    /// clock are captured alongside the simulation because a host holds them together: an
    /// order book with escrowed cash is state, not a view. Every system is captured as its own
    /// bundle, in the order the systems are listed.
    /// </summary>
    public static SimulationSnapshot Capture(
        Simulation simulation,
        SimulationClock clock,
        IReadOnlyList<SystemMarkets> markets,
        SimulationBots? bots = null)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(markets);

        return new SimulationSnapshot(
            simulation.Id,
            simulation.Name,
            simulation.Seed,
            simulation.Random.State,
            simulation.State,
            simulation.CurrentYear,
            [.. simulation.Players.Select(player => new PlayerSnapshot(player.Id, player.Name, player.Kind))],
            [.. markets.Select(market => CaptureSystem(market.Scope, market))],
            clock.ToSnapshot(),
            bots is null ? null : new BotsSnapshot([.. bots.Bots.Select(bot => bot.ToSnapshot())]));
    }

    /// <summary>
    /// Captures a run whose markets the caller holds one at a time, which is every single-system
    /// host; a run with several systems is captured through <see cref="Capture(Simulation, SimulationClock, IReadOnlyList{SystemMarkets}, SimulationBots?)"/>.
    /// </summary>
    public static SimulationSnapshot Capture(
        Simulation simulation,
        SimulationClock clock,
        Exchange exchange,
        OtcMarket otc,
        AuctionSchedule auctions,
        SimulationBots? bots = null)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(exchange);
        ArgumentNullException.ThrowIfNull(otc);
        ArgumentNullException.ThrowIfNull(auctions);

        if (simulation.Scopes.Count != 1)
        {
            throw new InvalidOperationException("This simulation runs " + simulation.Scopes.Count + " trading systems; capture it from its markets.");
        }

        return Capture(simulation, clock, [new SystemMarkets(simulation.Scopes[0], exchange, otc, auctions)], bots);
    }

    /// <summary>One system's rules, roster, books and markets, as a plain record.</summary>
    private static SystemSnapshot CaptureSystem(ISystemScope scope, SystemMarkets markets)
    {
        TradingSystem system = scope.TradingSystem;

        return new SystemSnapshot(
            new TradingSystemSnapshot(system.Id, system.Name, Snapshot(system.Parameters)),
            [.. scope.Sectors.Select(sector => new SectorSnapshot(
                sector.Name,
                sector.EmissionShare,
                [.. sector.AbatementMenu.Select(menu => new AbatementMenuSnapshot(
                    menu.Code,
                    menu.Name,
                    menu.AnnualReductionShare,
                    menu.UpfrontCostPerTonne,
                    menu.AnnualNetRevenuePerTonne,
                    menu.ImplementationYears,
                    menu.LifetimeYears))],
                sector.FreeAllocationShare,
                sector.EmissionVariationRange,
                sector.IntensityBenchmark,
                sector.AiShare,
                sector.AiDifficulty))],
            [.. scope.Companies.Select(company => new CompanySnapshot(
                company.Id,
                company.Name,
                company.Sector.Name,
                company.Owner.Id,
                company.Capital,
                company.EscrowedCash,
                company.OverdraftLimit))],
            [.. scope.Units.Select(unit => new UnitSnapshot(
                unit.Id,
                unit.Name,
                unit.Company.Id,
                unit.BaselineEmissions,
                unit.NormalOperatingProfit,
                unit.AutoTrade,
                [.. unit.AbatementOptions.Select(option => new AbatementOptionSnapshot(
                    option.Code,
                    option.Name,
                    option.UpfrontCost,
                    option.AnnualReduction,
                    option.ImplementationYears,
                    option.LifetimeYears,
                    option.AnnualNetRevenue))])
            {
                MaximumAbatementShare = unit.MaximumAbatementShare,
                AllocationFactor = unit.AllocationFactor,
                AllowReimplement = unit.AllowReimplement,
                AnnualOutput = unit.AnnualOutput,
            })],
            CaptureAllocation(scope.Allocation, scope.Units),
            CaptureAbatements(scope.Abatements, scope.Units, scope.Allocation.Years),
            scope.Ledger.ToSnapshot(),
            scope.Government.ToSnapshot(),
            new CashLedgerSnapshot(
                [.. scope.Cash.Movements.Select(movement => new CashMovementSnapshot(
                    movement.Sequence,
                    movement.Year,
                    movement.Company.Id,
                    movement.Category,
                    movement.Amount,
                    movement.Description))]),
            scope.Compliance.ToSnapshot(),
            new MarketJournalSnapshot(
                [.. scope.Journal.Trades.Select(trade => new MarketTradeSnapshot(
                    trade.Sequence,
                    trade.Year,
                    trade.Channel,
                    Project(trade.Product),
                    trade.Price,
                    trade.Volume,
                    trade.Buyer.Id,
                    trade.Seller?.Id,
                    trade.AtYearOffset))]),
            CaptureExchange(markets.Exchange),
            CaptureOtc(markets.Otc),
            new AuctionScheduleSnapshot([.. markets.Auctions.Auctions.Select(CaptureAuction)]))
        {
            Allotments = scope.Allotments.ToSnapshot(),
        };
    }

    /// <summary>
    /// Builds a fresh object graph from a snapshot and hands back the simulation with the
    /// markets and clock that belong to it. <paramref name="timeProvider"/> is the host's clock
    /// for wall time; a run restored while its clock was running keeps measuring from the
    /// instant it was started, so the caller supplies a provider that agrees with that instant.
    /// </summary>
    public static RestoredSimulation Restore(SimulationSnapshot snapshot, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(timeProvider);

        List<Player> playerList = [];
        Dictionary<int, Player> players = [];

        foreach (PlayerSnapshot player in snapshot.Players)
        {
            Player rebuilt = new(player.Id, player.Name, player.Kind);
            playerList.Add(rebuilt);
            players[player.Id] = rebuilt;
        }

        // Each system is rebuilt with its own sectors and companies first, then all of them are
        // handed to the simulation at once, in the snapshot's order: that order is what the
        // allocation draws and the restore follows.
        List<TradingSystem> systems = [];
        List<(SystemSnapshot Snapshot, Dictionary<int, Company> Companies, Dictionary<int, Unit> Units)> rosters = [];

        foreach (SystemSnapshot saved in snapshot.Systems)
        {
            List<Sector> sectorList = [];
            Dictionary<string, Sector> sectors = [];

            foreach (SectorSnapshot sector in saved.Sectors)
            {
                Sector rebuilt = new(
                    sector.Name,
                    sector.EmissionShare,
                    [.. sector.AbatementMenu.Select(menu => new AbatementMenu(
                        menu.Code,
                        menu.Name,
                        menu.AnnualReductionShare,
                        menu.UpfrontCostPerTonne,
                        menu.AnnualNetRevenuePerTonne,
                        menu.ImplementationYears,
                        menu.LifetimeYears))],
                    sector.FreeAllocationShare,
                    sector.EmissionVariationRange,
                    sector.IntensityBenchmark,
                    sector.AiShare,
                    sector.AiDifficulty);

                sectorList.Add(rebuilt);
                sectors[sector.Name] = rebuilt;
            }

            List<Company> companyList = [];
            Dictionary<int, Company> companies = [];

            foreach (CompanySnapshot company in saved.Companies)
            {
                Company rebuilt = Company.Restore(company, sectors[company.SectorName], players[company.OwnerPlayerId]);
                companyList.Add(rebuilt);
                companies[company.Id] = rebuilt;
            }

            Dictionary<int, Unit> units = [];

            foreach (UnitSnapshot unit in saved.Units)
            {
                Company company = companies[unit.CompanyId];
                List<AbatementOption> options =
                [
                    .. unit.AbatementOptions.Select(option => new AbatementOption(
                        option.Code,
                        option.Name,
                        option.UpfrontCost,
                        option.AnnualReduction,
                        option.ImplementationYears,
                        option.LifetimeYears,
                        option.AnnualNetRevenue)),
                ];

                Unit rebuilt = new(
                    unit.Id,
                    unit.Name,
                    company,
                    unit.BaselineEmissions,
                    options,
                    unit.NormalOperatingProfit,
                    allocationFactor: unit.AllocationFactor,
                    maximumAbatementShare: unit.MaximumAbatementShare,
                    allowReimplement: unit.AllowReimplement,
                    annualOutput: unit.AnnualOutput)
                {
                    AutoTrade = unit.AutoTrade,
                };

                company.AddUnit(rebuilt);
                units[unit.Id] = rebuilt;
            }

            // Lists, not the lookup dictionaries, feed the graph: the order the companies, units and
            // players come back in decides the allocation split, the reconciliation order and the
            // leaderboard, so it is the order the snapshot recorded and not whatever order a
            // dictionary happens to enumerate in.
            systems.Add(new TradingSystem(
                saved.TradingSystem.Id,
                saved.TradingSystem.Name,
                Rebuild(saved.TradingSystem.Parameters),
                sectorList,
                companyList));
            rosters.Add((saved, companies, units));
        }

        Simulation simulation = Simulation.Create(snapshot.Name, snapshot.Seed, systems, playerList);
        List<SystemMarkets> markets = [];
        Dictionary<int, Unit> allUnits = [];

        // The graph exists, so the components can be put back onto it. The stream is set last of
        // the simulation's own state: building the graph draws the business-as-usual growth, and
        // that draw must not survive the restore.
        for (int index = 0; index < simulation.Scopes.Count; index++)
        {
            SystemSnapshot saved = rosters[index].Snapshot;
            TradingSystemScope scope = simulation.Scopes[index];

            scope.Allocation.Restore(saved.Allocation);
            scope.Abatements.Restore(saved.Abatements);
            scope.Ledger.Restore(saved.Ledger);
            scope.Allotments.Restore(saved.Allotments);
            scope.Government.Restore(saved.Government);
            scope.Compliance.Restore(saved.Compliance);
            scope.Journal.Restore(saved.Journal);
            scope.Cash.Restore(saved.Cash);

            foreach ((int unitId, Unit unit) in rosters[index].Units)
            {
                allUnits[unitId] = unit;
            }

            Exchange exchange = new(scope);
            exchange.Restore(saved.Exchange);

            OtcMarket otc = new(scope);
            otc.Restore(saved.Otc);

            AuctionSchedule auctions = AuctionSchedule.Restore(
                scope,
                [.. saved.Auctions.Auctions.Select(auction => Auction.Restore(scope, auction))]);

            markets.Add(new SystemMarkets(scope, exchange, otc, auctions));
        }

        simulation.Restore(snapshot);
        simulation.Random.RestoreState(snapshot.RandomState);

        SimulationBots? bots = snapshot.Bots is { } fleet
            ? SimulationBots.Restore(
                [.. fleet.Bots.Select(bot => ComplianceBot.Restore(
                    simulation.FindCompany(bot.CompanyId),
                    [.. bot.UnitIds.Select(id => allUnits[id])],
                    simulation.Random,
                    bot))])
            : null;

        SimulationClock clock = new(
            simulation,
            timeProvider,
            new SimulationClockOptions
            {
                PauseAfterAuction = snapshot.Clock.PauseAfterAuction,
                AuctionNotice = snapshot.Clock.AuctionNotice,
                AutoResumeAfterAuction = snapshot.Clock.AutoResumeAfterAuction,
            });

        clock.Restore(snapshot.Clock);

        return new RestoredSimulation(simulation, clock, markets, bots);
    }

    private static ParametersSnapshot Snapshot(Parameters parameters)
    {
        return new ParametersSnapshot(
            parameters.Cap,
            parameters.AnnualCapReductionRate,
            parameters.FreeAllocationShare,
            parameters.Years,
            [.. parameters.BausGrowthBySector.Select(growth => new SectorBausGrowthSnapshot(
                growth.Sector,
                growth.MinAnnualRate,
                growth.MaxAnnualRate))],
            parameters.OffsetUsageLimit,
            parameters.BankingLimit,
            parameters.PenaltyPerTonne,
            parameters.PenaltyAllowanceDebit,
            parameters.AuctionFloorPrice,
            parameters.AuctionCeilingPrice,
            parameters.AuctionsPerYear,
            parameters.YearLength,
            parameters.AuctionDuration,
            parameters.VolatilityBand,
            parameters.OverdraftInterestRate,
            parameters.GovernmentReserveToAuctionPercent,
            parameters.ForwardVintageShare,
            parameters.ExchangeAccess,
            parameters.OtcAccess,
            parameters.LeaderboardVisible,
            parameters.AiTradeAssistance,
            parameters.AiDifficulty,
            parameters.AutomaticSurrender,
            parameters.UnlimitedBanking,
            parameters.CarbonPenaltyMultiplier,
            parameters.MarketOrderVariationLimit,
            [.. parameters.FreeAllocationShareByYear],
            parameters.EmissionVariationRange,
            parameters.LinearCapReduction,
            [.. parameters.ForwardVintageShares],
            parameters.AutomaticBanking,
            parameters.UnlimitedBudget,
            parameters.CurrencyCode,
            parameters.CurrencySymbol,
            parameters.OffsetCarryOverLimit,
            parameters.GovernmentReservePercent,
            parameters.OffsetsFromOtherSystemsLimit);
    }

    private static Parameters Rebuild(ParametersSnapshot snapshot)
    {
        return new Parameters
        {
            Cap = snapshot.Cap,
            AnnualCapReductionRate = snapshot.AnnualCapReductionRate,
            FreeAllocationShare = snapshot.FreeAllocationShare,
            Years = snapshot.Years,
            BausGrowthBySector =
            [
                .. snapshot.BausGrowthBySector.Select(growth => new SectorBausGrowth(
                    growth.Sector,
                    growth.MinAnnualRate,
                    growth.MaxAnnualRate)),
            ],
            OffsetUsageLimit = snapshot.OffsetUsageLimit,
            BankingLimit = snapshot.BankingLimit,
            PenaltyPerTonne = snapshot.PenaltyPerTonne,
            PenaltyAllowanceDebit = snapshot.PenaltyAllowanceDebit,
            AuctionFloorPrice = snapshot.AuctionFloorPrice,
            AuctionCeilingPrice = snapshot.AuctionCeilingPrice,
            AuctionsPerYear = snapshot.AuctionsPerYear,
            YearLength = snapshot.YearLength,
            AuctionDuration = snapshot.AuctionDuration,
            VolatilityBand = snapshot.VolatilityBand,
            OverdraftInterestRate = snapshot.OverdraftInterestRate,
            GovernmentReserveToAuctionPercent = snapshot.GovernmentReserveToAuctionPercent,
            ForwardVintageShare = snapshot.ForwardVintageShare,
            ExchangeAccess = snapshot.ExchangeAccess,
            OtcAccess = snapshot.OtcAccess,
            LeaderboardVisible = snapshot.LeaderboardVisible,
            AiTradeAssistance = snapshot.AiTradeAssistance,
            AiDifficulty = snapshot.AiDifficulty,
            AutomaticSurrender = snapshot.AutomaticSurrender,
            UnlimitedBanking = snapshot.UnlimitedBanking,
            CarbonPenaltyMultiplier = snapshot.CarbonPenaltyMultiplier,
            MarketOrderVariationLimit = snapshot.MarketOrderVariationLimit,
            FreeAllocationShareByYear = [.. snapshot.FreeAllocationShareByYear ?? []],
            EmissionVariationRange = snapshot.EmissionVariationRange,
            LinearCapReduction = snapshot.LinearCapReduction,
            ForwardVintageShares = [.. snapshot.ForwardVintageShares ?? []],
            AutomaticBanking = snapshot.AutomaticBanking,
            UnlimitedBudget = snapshot.UnlimitedBudget,
            CurrencyCode = snapshot.CurrencyCode,
            CurrencySymbol = snapshot.CurrencySymbol,
            OffsetCarryOverLimit = snapshot.OffsetCarryOverLimit,
            GovernmentReservePercent = snapshot.GovernmentReservePercent,
            OffsetsFromOtherSystemsLimit = snapshot.OffsetsFromOtherSystemsLimit,
        };
    }

    private static AllocationPlanSnapshot CaptureAllocation(AllocationPlan plan, IReadOnlyList<Unit> units)
    {
        return new AllocationPlanSnapshot(
            [.. plan.Years.Select(plan.CapForYear)],
            [.. plan.Years.Select(plan.FreeAllocationForYear)],
            [.. units.Select(unit => new UnitAllocationSnapshot(
                unit.Id,
                plan.BausGrowthFor(unit),
                [.. plan.Years.Select(year => plan.FreeAllocationFor(unit, year))],
                [.. plan.Years.Select(year => plan.BausEmissionsFor(unit, year))],
                [.. plan.Years.Select(year => plan.OffsetSupplyFor(unit, year))]))]);
    }

    private static AbatementPortfolioSnapshot CaptureAbatements(
        AbatementPortfolio portfolio,
        IReadOnlyList<Unit> units,
        IReadOnlyList<int> years)
    {
        List<UnitYearSnapshot> shutdowns = [];

        foreach (Unit unit in units)
        {
            foreach (int year in years)
            {
                if (portfolio.IsShutDown(unit, year))
                {
                    shutdowns.Add(new UnitYearSnapshot(unit.Id, year));
                }
            }
        }

        return new AbatementPortfolioSnapshot(
            [.. portfolio.All.Select(project => new ImplementedAbatementSnapshot(
                project.Unit.Id,
                OptionIndex(project.Unit, project.Option),
                project.Option.Code,
                project.ImplementedIn,
                project.OperatingFromYear,
                project.ExpiresAfterYear,
                project.StartsAt))],
            shutdowns);
    }

    private static int OptionIndex(Unit unit, AbatementOption option)
    {
        for (int index = 0; index < unit.AbatementOptions.Count; index++)
        {
            if (ReferenceEquals(unit.AbatementOptions[index], option))
            {
                return index;
            }
        }

        throw new InvalidOperationException(
            $"Abatement '{option.Code}' is implemented on unit '{unit.Name}' but is not on its menu.");
    }

    internal static ExchangeSnapshot CaptureExchange(Exchange exchange)
    {
        return new ExchangeSnapshot(
            [.. exchange.Products
                .OrderBy(product => product.Kind)
                .ThenBy(product => product.Vintage)
                .Select(product => CaptureBook(exchange.Book(product)))],
            exchange.LastOrderId);
    }

    private static OrderSnapshot Capture(Order order, ProductSnapshot product) => new(
        order.Id,
        order.Unit.Id,
        order.Company.Id,
        product,
        order.Side,
        order.Kind,
        order.FillPolicy,
        order.Volume,
        order.Price,
        order.StopPrice,
        order.FilledVolume,
        order.Status,
        order.EscrowedCash)
    {
        Year = order.Year,
    };

    private static OrderBookSnapshot CaptureBook(OrderBook book)
    {
        ProductSnapshot product = Project(book.Product);

        return new OrderBookSnapshot(
            product,
            book.LastTradePrice,
            [.. book.OpenOrders.Select(order => Capture(order, product))],
            [.. book.Trades.Select(trade => new BookTradeSnapshot(
                trade.Sequence,
                product,
                trade.BuyOrderId,
                trade.SellOrderId,
                trade.Price,
                trade.Volume))])
        {
            ClosedOrders = [.. book.Orders.Where(order => order.Status is OrderStatus.Filled or OrderStatus.Cancelled).Select(order => Capture(order, product))],
        };
    }

    private static OtcMarketSnapshot CaptureOtc(OtcMarket otc)
    {
        return new OtcMarketSnapshot(
            [.. otc.Offers.Select(offer => new OtcOfferSnapshot(
                offer.Id,
                offer.Seller.Id,
                offer.Buyer.Id,
                Project(offer.Product),
                offer.Price,
                offer.Volume,
                offer.State,
                offer.Year,
                offer.GroupId))]);
    }

    private static AuctionSnapshot CaptureAuction(Auction auction)
    {
        HashSet<int> served =
        [
            .. auction.Results
                .SelectMany(result => result.Awards)
                .Select(award => award.Bid.Id),
        ];

        return new AuctionSnapshot(
            auction.Year,
            auction.Sequence,
            [.. auction.Lots.Select(lot => new AuctionLotSnapshot(lot.Vintage, lot.Volume, lot.IsForward))],
            auction.IsCleared,
            auction.UnsoldVolume,
            [.. auction.Bids.Select(bid => new AuctionBidSnapshot(
                bid.Id,
                bid.Unit.Id,
                bid.Unit.Company.Id,
                bid.Vintage,
                bid.Price,
                bid.Volume,
                served.Contains(bid.Id)))],
            [.. auction.Results.Select(result => new AuctionResultSnapshot(
                result.Vintage,
                result.OfferedVolume,
                result.ClearingPrice,
                [.. result.Awards.Select(award => new AuctionAwardSnapshot(award.Bid.Id, award.Volume, award.Cost))],
                [.. result.Rejected.Select(bid => bid.Id)]))]);
    }

    private static ProductSnapshot Project(Product product) => new(product.Kind, product.Vintage);
}
