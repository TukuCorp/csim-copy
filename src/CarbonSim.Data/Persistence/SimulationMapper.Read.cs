using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Data.Persistence;

/// <summary>
/// Turns a saved run into engine state and engine state into a saved run. Everything the
/// database knows about the engine lives here: the tables themselves are flat, and this is
/// where the engine's object graph is taken apart and put back together.
/// </summary>
/// <remarks>
/// Two habits keep the mapping faithful. Lists that have an engine order are stored with the
/// order they need and read back in it, and values the engine drew from its random stream are
/// stored rather than recomputed, so loading a run never advances the stream.
/// </remarks>
/// <summary>
/// The reading half of the mapper: a saved run turned back into engine state. It is a partial
/// class beside the writing half so neither file grows past what a reader can hold at once.
/// </summary>
public static partial class SimulationMapper
{
    public static SimulationSnapshot ToSnapshot(SavedRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        List<SystemSnapshot> systems =
        [
            .. run.TradingSystems
                .OrderBy(system => system.TradingSystemId)
                .Select(system => ToSystemSnapshot(Only(run, system))),
        ];

        ILookup<int, BotUnitRecord> unitsByBot = run.BotUnits.ToLookup(unit => unit.BotId);
        ILookup<int, BotTriggerTimeRecord> triggerTimesByBot = run.BotTriggerTimes.ToLookup(time => time.BotId);
        ILookup<int, BotTriggerDoneRecord> doneByBot = run.BotTriggerDone.ToLookup(done => done.BotId);
        ILookup<int, BotBidSectionRecord> sectionsByBot = run.BotBidSections.ToLookup(section => section.BotId);

        return new SimulationSnapshot(
            run.Root.SimulationId,
            run.Root.Name,
            run.Root.Seed,
            run.Root.RandomState,
            run.Root.State,
            run.Root.CurrentYear,
            [
                .. run.Players
                    .OrderBy(player => player.PlayerId)
                    .Select(player => new PlayerSnapshot(player.PlayerId, player.Name, player.Kind)),
            ],
            systems,
            SnapshotClock(run),
            run.Bots.Count == 0
                ? null
                : new BotsSnapshot(
                    [
                        .. run.Bots
                            .OrderBy(bot => bot.BotId)
                            .Select(bot => new BotSnapshot(
                                bot.CompanyId,
                                [.. unitsByBot[bot.BotId].OrderBy(unit => unit.UnitId).Select(unit => unit.UnitId)],
                                new BotSettingsSnapshot(
                                    bot.Difficulty,
                                    bot.AbatementMargin,
                                    bot.BidPriceNoise,
                                    bot.BidVolumeFraction,
                                    bot.OffsetDiscount,
                                    bot.ReservationPriceFactor),
                                bot.ExpectedPrice,
                                [
                                    .. triggerTimesByBot[bot.BotId]
                                        .OrderBy(time => time.Trigger)
                                        .Select(time => new BotTriggerTimeSnapshot(time.Trigger, time.AtFractionOfYear)),
                                ],
                                [
                                    .. doneByBot[bot.BotId]
                                        .OrderBy(done => done.Year)
                                        .ThenBy(done => done.Trigger)
                                        .Select(done => new BotTriggerDoneSnapshot(done.Year, done.Trigger)),
                                ],
                                [
                                    .. sectionsByBot[bot.BotId]
                                        .OrderBy(section => section.Year)
                                        .ThenBy(section => section.Section)
                                        .Select(section => new BotSectionSnapshot(section.Year, section.Section)),
                                ])),
                    ]));
    }

    /// <summary>The rows that belong to one system, in the shape a single-system save has.</summary>
    private static SavedRun Only(SavedRun run, TradingSystemRecord system)
    {
        int systemId = system.TradingSystemId;
        HashSet<int> companies = [.. run.Companies.Where(company => company.TradingSystemId == systemId).Select(company => company.CompanyId)];
        HashSet<int> units = [.. run.Units.Where(unit => companies.Contains(unit.CompanyId)).Select(unit => unit.UnitId)];

        return new SavedRun
        {
            Root = run.Root,
            TradingSystems = [system],
            Parameters = [.. run.Parameters.Where(row => row.TradingSystemId == systemId)],
            BausGrowth = [.. run.BausGrowth.Where(row => row.TradingSystemId == systemId)],
            Sectors = [.. run.Sectors.Where(row => row.TradingSystemId == systemId)],
            AbatementMenu = [.. run.AbatementMenu.Where(row => row.TradingSystemId == systemId)],
            Players = run.Players,
            Companies = [.. run.Companies.Where(row => row.TradingSystemId == systemId)],
            Units = [.. run.Units.Where(row => units.Contains(row.UnitId))],
            AbatementOptions = [.. run.AbatementOptions.Where(row => units.Contains(row.UnitId))],
            AllocationYears = [.. run.AllocationYears.Where(row => row.TradingSystemId == systemId)],
            UnitAllocations = [.. run.UnitAllocations.Where(row => units.Contains(row.UnitId))],
            UnitAllotments = [.. run.UnitAllotments.Where(row => units.Contains(row.UnitId))],
            UnitAllocationYears = [.. run.UnitAllocationYears.Where(row => units.Contains(row.UnitId))],
            ImplementedAbatements = [.. run.ImplementedAbatements.Where(row => units.Contains(row.UnitId))],
            Shutdowns = [.. run.Shutdowns.Where(row => units.Contains(row.UnitId))],
            LedgerAvailable = [.. run.LedgerAvailable.Where(row => companies.Contains(row.CompanyId))],
            LedgerEscrowed = [.. run.LedgerEscrowed.Where(row => companies.Contains(row.CompanyId))],
            LedgerGrantedYears = [.. run.LedgerGrantedYears.Where(row => row.TradingSystemId == systemId)],
            Governments = [.. run.Governments.Where(row => row.TradingSystemId == systemId)],
            GovernmentReserves = [.. run.GovernmentReserves.Where(row => row.TradingSystemId == systemId)],
            GovernmentIssued = [.. run.GovernmentIssued.Where(row => row.TradingSystemId == systemId)],
            CashMovements = [.. run.CashMovements.Where(row => row.TradingSystemId == systemId)],
            Compliances = [.. run.Compliances.Where(row => companies.Contains(row.CompanyId))],
            Fines = [.. run.Fines.Where(row => row.TradingSystemId == systemId)],
            Reconciled = [.. run.Reconciled.Where(row => companies.Contains(row.CompanyId))],
            SurrenderInstructions = [.. run.SurrenderInstructions.Where(row => companies.Contains(row.CompanyId))],
            JournalTrades = [.. run.JournalTrades.Where(row => row.TradingSystemId == systemId)],
            Exchanges = [.. run.Exchanges.Where(row => row.TradingSystemId == systemId)],
            OrderBooks = [.. run.OrderBooks.Where(row => row.TradingSystemId == systemId)],
            Orders = [.. run.Orders.Where(row => row.TradingSystemId == systemId)],
            BookTrades = [.. run.BookTrades.Where(row => row.TradingSystemId == systemId)],
            OtcOffers = [.. run.OtcOffers.Where(row => row.TradingSystemId == systemId)],
            Auctions = [.. run.Auctions.Where(row => row.TradingSystemId == systemId)],
            AuctionLots = [.. run.AuctionLots.Where(row => row.TradingSystemId == systemId)],
            AuctionBids = [.. run.AuctionBids.Where(row => row.TradingSystemId == systemId)],
            AuctionResults = [.. run.AuctionResults.Where(row => row.TradingSystemId == systemId)],
            AuctionAwards = [.. run.AuctionAwards.Where(row => row.TradingSystemId == systemId)],
            AuctionRejectedBids = [.. run.AuctionRejectedBids.Where(row => row.TradingSystemId == systemId)],
            Clock = run.Clock,
            Bots = run.Bots,
            BotUnits = run.BotUnits,
            BotTriggerTimes = run.BotTriggerTimes,
            BotTriggerDone = run.BotTriggerDone,
            BotBidSections = run.BotBidSections,
        };
    }


    private static SystemSnapshot ToSystemSnapshot(SavedRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        Guid id = run.Root.SimulationId;
        TradingSystemRecord system = run.TradingSystems.Single();
        ParametersRecord parameters = run.Parameters.Single();

        ILookup<string, AbatementMenuRecord> menuBySector = run.AbatementMenu.ToLookup(entry => entry.Sector);
        ILookup<int, AbatementOptionRecord> optionsByUnit = run.AbatementOptions.ToLookup(option => option.UnitId);
        ILookup<int, UnitAllocationYearRecord> allocationYearsByUnit = run.UnitAllocationYears.ToLookup(year => year.UnitId);
        ILookup<int, ImplementedAbatementRecord> projectsByUnit = run.ImplementedAbatements.ToLookup(project => project.UnitId);
        ILookup<int, ShutdownRecord> shutdownsByUnit = run.Shutdowns.ToLookup(shutdown => shutdown.UnitId);
        ILookup<(ProductKind Kind, int Vintage), OrderSnapshot> ordersByBook = run.Orders
            .OrderBy(order => order.OrderId)
            .ToLookup(
                order => (order.ProductKind, order.Vintage),
                order => new OrderSnapshot(
                    order.OrderId,
                    order.UnitId,
                    order.CompanyId,
                    new ProductSnapshot(order.ProductKind, order.Vintage),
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
                });
        ILookup<(ProductKind Kind, int Vintage), BookTradeRecord> tradesByBook = run.BookTrades.ToLookup(trade => (trade.ProductKind, trade.Vintage));
        ILookup<(int Year, int Sequence), AuctionLotRecord> lotsByAuction = run.AuctionLots.ToLookup(lot => (lot.Year, lot.Sequence));
        ILookup<(int Year, int Sequence), AuctionBidRecord> bidsByAuction = run.AuctionBids.ToLookup(bid => (bid.Year, bid.Sequence));
        ILookup<(int Year, int Sequence), AuctionResultRecord> resultsByAuction = run.AuctionResults.ToLookup(result => (result.Year, result.Sequence));
        ILookup<(int Year, int Sequence, int Vintage), AuctionAwardRecord> awardsByResult = run.AuctionAwards.ToLookup(award => (award.Year, award.Sequence, award.Vintage));
        ILookup<(int Year, int Sequence, int Vintage), AuctionRejectedBidRecord> rejectedByResult = run.AuctionRejectedBids.ToLookup(rejected => (rejected.Year, rejected.Sequence, rejected.Vintage));


        // The two buckets are read back exactly as they were stored: a key with a zero balance is
        // a key the engine has, and dropping it here would be a change of state.
        List<LedgerBalanceSnapshot> available =
        [
            .. run.LedgerAvailable
                .OrderBy(balance => balance.CompanyId)
                .ThenBy(balance => balance.ProductKind)
                .ThenBy(balance => balance.Vintage)
                .Select(balance => new LedgerBalanceSnapshot(
                    balance.CompanyId,
                    new ProductSnapshot(balance.ProductKind, balance.Vintage),
                    balance.Volume)
                {
                    OriginSystemId = balance.OriginSystemId,
                }),
        ];

        List<LedgerBalanceSnapshot> escrowed =
        [
            .. run.LedgerEscrowed
                .OrderBy(balance => balance.CompanyId)
                .ThenBy(balance => balance.ProductKind)
                .ThenBy(balance => balance.Vintage)
                .Select(balance => new LedgerBalanceSnapshot(
                    balance.CompanyId,
                    new ProductSnapshot(balance.ProductKind, balance.Vintage),
                    balance.Volume)
                {
                    OriginSystemId = balance.OriginSystemId,
                }),
        ];

        List<VintageVolumeSnapshot> reserve =
        [
            .. run.GovernmentReserves
                .OrderBy(vintage => vintage.Vintage)
                .Select(vintage => new VintageVolumeSnapshot(vintage.Vintage, vintage.Volume)),
        ];

        List<VintageVolumeSnapshot> issued =
        [
            .. run.GovernmentIssued
                .OrderBy(vintage => vintage.Vintage)
                .Select(vintage => new VintageVolumeSnapshot(vintage.Vintage, vintage.Volume)),
        ];

        return new SystemSnapshot(
            new TradingSystemSnapshot(
                system.TradingSystemId,
                system.Name,
                new ParametersSnapshot(
                    parameters.Cap,
                    parameters.AnnualCapReductionRate,
                    parameters.FreeAllocationShare,
                    parameters.Years,
                    [
                        .. run.BausGrowth
                            .OrderBy(growth => growth.BausGrowthId)
                            .Select(growth => new SectorBausGrowthSnapshot(growth.Sector, growth.MinAnnualRate, growth.MaxAnnualRate)),
                    ],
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
                    parameters.FreeAllocationShareByYear ?? [],
                    parameters.EmissionVariationRange,
                    parameters.LinearCapReduction,
                    parameters.ForwardVintageShares ?? [],
                    parameters.AutomaticBanking,
                    parameters.UnlimitedBudget,
                    parameters.CurrencyCode ?? "USD",
                    parameters.CurrencySymbol ?? "$",
                    parameters.OffsetCarryOverLimit,
                    parameters.GovernmentReservePercent,
                    parameters.OffsetsFromOtherSystemsLimit)),
            [
                .. run.Sectors
                    .OrderBy(sector => sector.Name, StringComparer.Ordinal)
                    .Select(sector => new SectorSnapshot(
                        sector.Name,
                        sector.EmissionShare,
                        [
                            .. menuBySector[sector.Name]
                                .OrderBy(entry => entry.Ordinal)
                                .Select(entry => new AbatementMenuSnapshot(
                                    entry.Code,
                                    entry.Name,
                                    entry.AnnualReductionShare,
                                    entry.UpfrontCostPerTonne,
                                    entry.AnnualNetRevenuePerTonne,
                                    entry.ImplementationYears,
                                    entry.LifetimeYears)),
                        ],
                        sector.FreeAllocationShare,
                        sector.EmissionVariationRange,
                        sector.IntensityBenchmark,
                        sector.AiShare,
                        sector.AiDifficulty)),
            ],
            [
                .. run.Companies
                    .OrderBy(company => company.CompanyId)
                    .Select(company => new CompanySnapshot(
                        company.CompanyId,
                        company.Name,
                        company.Sector,
                        company.OwnerPlayerId,
                        company.Capital,
                        company.EscrowedCash,
                        company.OverdraftLimit)),
            ],
            [
                .. run.Units
                    .OrderBy(unit => unit.UnitId)
                    .Select(unit => new UnitSnapshot(
                        unit.UnitId,
                        unit.Name,
                        unit.CompanyId,
                        unit.BaselineEmissions,
                        unit.NormalOperatingProfit,
                        unit.AutoTrade,
                        [
                            .. optionsByUnit[unit.UnitId]
                                .OrderBy(option => option.Ordinal)
                                .Select(option => new AbatementOptionSnapshot(
                                    option.Code,
                                    option.Name,
                                    option.UpfrontCost,
                                    option.AnnualReduction,
                                    option.ImplementationYears,
                                    option.LifetimeYears,
                                    option.AnnualNetRevenue)),
                        ])
                    {
                        MaximumAbatementShare = unit.MaximumAbatementShare,
                        AllocationFactor = unit.AllocationFactor,
                        AllowReimplement = unit.AllowReimplement,
                        AnnualOutput = unit.AnnualOutput,
                    }),
            ],
            new AllocationPlanSnapshot(
                [
                    .. run.AllocationYears.OrderBy(year => year.Year).Select(year => year.Cap),
                ],
                [
                    .. run.AllocationYears.OrderBy(year => year.Year).Select(year => year.FreeAllocation),
                ],
                [
                    .. run.UnitAllocations
                        .OrderBy(allocation => allocation.UnitId)
                        .Select(allocation => new UnitAllocationSnapshot(
                            allocation.UnitId,
                            allocation.BausGrowth,
                            [
                                .. allocationYearsByUnit[allocation.UnitId].OrderBy(year => year.Year).Select(year => year.FreeAllocation),
                            ],
                            [
                                .. allocationYearsByUnit[allocation.UnitId].OrderBy(year => year.Year).Select(year => year.BausEmissions),
                            ],
                            [
                                .. allocationYearsByUnit[allocation.UnitId].OrderBy(year => year.Year).Select(year => year.OffsetSupply),
                            ])),
                ]),
            new AbatementPortfolioSnapshot(
                [
                    .. run.ImplementedAbatements
                        .OrderBy(project => project.UnitId)
                        .ThenBy(project => project.OptionIndex)
                        .ThenBy(project => project.ImplementedIn)
                        .Select(project => new ImplementedAbatementSnapshot(
                            project.UnitId,
                            project.OptionIndex,
                            project.OptionCode,
                            project.ImplementedIn,
                            project.OperatingFromYear,
                            project.ExpiresAfterYear,
                            project.StartsAt)),
                ],
                [
                    .. run.Shutdowns
                        .OrderBy(shutdown => shutdown.UnitId)
                        .ThenBy(shutdown => shutdown.Year)
                        .Select(shutdown => new UnitYearSnapshot(shutdown.UnitId, shutdown.Year)),
                ]),
            new AllowanceLedgerSnapshot(
                available,
                escrowed,
                [.. run.LedgerGrantedYears.OrderBy(year => year.Year).Select(year => year.Year)]),
            new GovernmentSnapshot(
                run.Governments.SingleOrDefault()?.Revenue ?? 0m,
                run.Governments.SingleOrDefault()?.HasIssued ?? false,
                reserve,
                issued),
            new CashLedgerSnapshot(
                [
                    .. run.CashMovements
                        .OrderBy(movement => movement.Sequence)
                        .Select(movement => new CashMovementSnapshot(
                            movement.Sequence,
                            movement.Year,
                            movement.CompanyId,
                            movement.Category,
                            movement.Amount,
                            movement.Description)),
                ]),
            new ComplianceRegisterSnapshot(
                [
                    .. run.Compliances
                        .OrderBy(result => result.Year)
                        .ThenBy(result => result.CompanyId)
                        .Select(result => new CompanyComplianceSnapshot(
                            result.Year,
                            result.CompanyId,
                            result.Obligation,
                            result.OffsetsSurrendered,
                            result.AllowancesSurrendered,
                            result.Banked,
                            result.Forfeited,
                            result.Shortfall,
                            result.PenaltyCash,
                            result.PenaltyAllowanceDebit,
                            result.OffsetsForfeited,
                            result.OffsetsFromOtherSystems)),
                ],
                [
                    .. run.Fines
                        .OrderBy(fine => fine.FineId)
                        .Select(fine => new FineSnapshot(
                            fine.FineId,
                            fine.UnitId,
                            fine.CompanyId,
                            fine.Amount,
                            fine.Description,
                            fine.Year)),
                ],
                [
                    .. run.Reconciled
                        .OrderBy(reconciled => reconciled.CompanyId)
                        .ThenBy(reconciled => reconciled.Year)
                        .Select(reconciled => new CompanyYearSnapshot(reconciled.CompanyId, reconciled.Year)),
                ],
                [
                    .. run.SurrenderInstructions
                        .OrderBy(instruction => instruction.CompanyId)
                        .ThenBy(instruction => instruction.Year)
                        .Select(instruction => new SurrenderInstructionSnapshot(
                            instruction.CompanyId,
                            instruction.Year,
                            instruction.Allowances,
                            instruction.Offsets,
                            instruction.Bank)),
                ]),
            new MarketJournalSnapshot(
                [
                    .. run.JournalTrades
                        .OrderBy(trade => trade.Sequence)
                        .Select(trade => new MarketTradeSnapshot(
                            trade.Sequence,
                            trade.Year,
                            trade.Channel,
                            new ProductSnapshot(trade.ProductKind, trade.Vintage),
                            trade.Price,
                            trade.Volume,
                            trade.BuyerCompanyId,
                            trade.SellerCompanyId,
                            trade.AtYearOffset)),
                ]),
            new ExchangeSnapshot(
                [
                    .. run.OrderBooks
                        .OrderBy(book => book.ProductKind)
                        .ThenBy(book => book.Vintage)
                        .Select(book => new OrderBookSnapshot(
                            new ProductSnapshot(book.ProductKind, book.Vintage),
                            book.LastTradePrice,
                            [.. ordersByBook[(book.ProductKind, book.Vintage)].Where(order => !IsClosed(order))],
                            [
                                .. tradesByBook[(book.ProductKind, book.Vintage)]
                                    .OrderBy(trade => trade.Sequence)
                                    .Select(trade => new BookTradeSnapshot(
                                        trade.Sequence,
                                        new ProductSnapshot(trade.ProductKind, trade.Vintage),
                                        trade.BuyOrderId,
                                        trade.SellOrderId,
                                        trade.Price,
                                        trade.Volume)),
                            ])
                        {
                            ClosedOrders = [.. ordersByBook[(book.ProductKind, book.Vintage)].Where(IsClosed)],
                        }),
                ],
                run.Exchanges.SingleOrDefault()?.LastOrderId ?? 0L),
            new OtcMarketSnapshot(
                [
                    .. run.OtcOffers
                        .OrderBy(offer => offer.OfferId)
                        .Select(offer => new OtcOfferSnapshot(
                            offer.OfferId,
                            offer.SellerUnitId,
                            offer.BuyerUnitId,
                            new ProductSnapshot(offer.ProductKind, offer.Vintage),
                            offer.Price,
                            offer.Volume,
                            offer.State,
                            offer.Year,
                            offer.GroupId)),
                ]),
            new AuctionScheduleSnapshot(
                [
                    .. run.Auctions
                        .OrderBy(auction => auction.Year)
                        .ThenBy(auction => auction.Sequence)
                        .Select(auction => new AuctionSnapshot(
                            auction.Year,
                            auction.Sequence,
                            [
                                .. lotsByAuction[(auction.Year, auction.Sequence)]
                                    .OrderBy(lot => lot.Vintage)
                                    .Select(lot => new AuctionLotSnapshot(lot.Vintage, lot.Volume, lot.IsForward)),
                            ],
                            auction.IsCleared,
                            auction.UnsoldVolume,
                            [
                                .. bidsByAuction[(auction.Year, auction.Sequence)]
                                    .OrderBy(bid => bid.BidId)
                                    .Select(bid => new AuctionBidSnapshot(
                                        bid.BidId,
                                        bid.UnitId,
                                        bid.CompanyId,
                                        bid.Vintage,
                                        bid.Price,
                                        bid.Volume,
                                        bid.Won)),
                            ],
                            [
                                .. resultsByAuction[(auction.Year, auction.Sequence)]
                                    .OrderBy(result => result.Vintage)
                                    .Select(result => new AuctionResultSnapshot(
                                        result.Vintage,
                                        result.OfferedVolume,
                                        result.ClearingPrice,
                                        [
                                            .. awardsByResult[(result.Year, result.Sequence, result.Vintage)]
                                                .OrderBy(award => award.BidId)
                                                .Select(award => new AuctionAwardSnapshot(award.BidId, award.Volume, award.Cost)),
                                        ],
                                        [
                                            .. rejectedByResult[(result.Year, result.Sequence, result.Vintage)]
                                                .OrderBy(rejected => rejected.BidId)
                                                .Select(rejected => rejected.BidId),
                                        ])),
                            ])),
                ]))
        {
            Allotments = new UnitAllotmentsSnapshot(
            [
                .. run.UnitAllotments
                    .OrderBy(allotment => allotment.UnitId)
                    .ThenBy(allotment => allotment.ProductKind)
                    .ThenBy(allotment => allotment.Vintage)
                    .Select(allotment => new UnitAllotmentSnapshot(
                        allotment.UnitId,
                        new ProductSnapshot(allotment.ProductKind, allotment.Vintage),
                        allotment.Volume)),
            ]),
        };
    }

    /// <summary>A filled or cancelled order is kept for its owner's history; only the others go back on the book.</summary>
    private static bool IsClosed(OrderSnapshot order) => order.Status is OrderStatus.Filled or OrderStatus.Cancelled;

    private static IEnumerable<BotRecord> BotRecords(Guid id, BotsSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            yield break;
        }

        for (int index = 0; index < snapshot.Bots.Count; index++)
        {
            BotSnapshot bot = snapshot.Bots[index];

            yield return new BotRecord
            {
                SimulationId = id,
                BotId = index + 1,
                CompanyId = bot.CompanyId,
                ExpectedPrice = bot.ExpectedPrice,
                Difficulty = bot.Settings.Difficulty,
                AbatementMargin = bot.Settings.AbatementMargin,
                BidPriceNoise = bot.Settings.BidPriceNoise,
                BidVolumeFraction = bot.Settings.BidVolumeFraction,
                OffsetDiscount = bot.Settings.OffsetDiscount,
                ReservationPriceFactor = bot.Settings.ReservationPriceFactor,
            };
        }
    }

    private static ClockSnapshot SnapshotClock(SavedRun run)
    {
        ClockRecord clock = run.Clock ?? new ClockRecord
        {
            SimulationId = run.Root.SimulationId,
            State = run.Root.State,
            CurrentYear = run.Root.CurrentYear,
        };

        return new ClockSnapshot(
            clock.State,
            clock.CurrentYear,
            clock.Elapsed,
            clock.RunningSince,
            clock.HaltAt,
            clock.OpenNoticedThrough,
            clock.OpenedThrough,
            clock.CloseNoticedThrough,
            clock.ClosedThrough,
            clock.HaltedForYearEnd,
            clock.PauseAfterAuction,
            clock.AuctionNotice,
            clock.ResumeAt,
            clock.AutoResumeAfterAuction);
    }
}
