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
public static partial class SimulationMapper
{
    /// <summary>
    /// Turns the run into rows. Each system is mapped on its own and the bundles are put together, so
    /// a run with one system produces exactly the rows it always did and a run with several keeps each
    /// system's books apart under the same simulation.
    /// </summary>
    public static SavedRun ToSavedRun(SimulationSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        List<SavedRun> bundles =
        [
            .. snapshot.Systems.Select(system => ToSavedRun(snapshot.Id, system, snapshot.Players, snapshot.Clock, snapshot.Bots)),
        ];

        SavedRun first = bundles[0];

        return new SavedRun
        {
            Root = new SimulationRecord
            {
                SimulationId = snapshot.Id,
                Name = snapshot.Name,
                Seed = snapshot.Seed,
                RandomState = snapshot.RandomState,
                State = snapshot.State,
                CurrentYear = snapshot.CurrentYear,
            },
            TradingSystems = [.. bundles.SelectMany(bundle => bundle.TradingSystems)],
            Parameters = [.. bundles.SelectMany(bundle => bundle.Parameters)],
            BausGrowth = [.. bundles.SelectMany(bundle => bundle.BausGrowth)],
            Sectors = [.. bundles.SelectMany(bundle => bundle.Sectors)],
            AbatementMenu = [.. bundles.SelectMany(bundle => bundle.AbatementMenu)],
            Players = first.Players,
            Companies = [.. bundles.SelectMany(bundle => bundle.Companies)],
            Units = [.. bundles.SelectMany(bundle => bundle.Units)],
            AbatementOptions = [.. bundles.SelectMany(bundle => bundle.AbatementOptions)],
            AllocationYears = [.. bundles.SelectMany(bundle => bundle.AllocationYears)],
            UnitAllocations = [.. bundles.SelectMany(bundle => bundle.UnitAllocations)],
            UnitAllocationYears = [.. bundles.SelectMany(bundle => bundle.UnitAllocationYears)],
            ImplementedAbatements = [.. bundles.SelectMany(bundle => bundle.ImplementedAbatements)],
            Shutdowns = [.. bundles.SelectMany(bundle => bundle.Shutdowns)],
            LedgerAvailable = [.. bundles.SelectMany(bundle => bundle.LedgerAvailable)],
            LedgerEscrowed = [.. bundles.SelectMany(bundle => bundle.LedgerEscrowed)],
            LedgerGrantedYears = [.. bundles.SelectMany(bundle => bundle.LedgerGrantedYears)],
            UnitAllotments = [.. bundles.SelectMany(bundle => bundle.UnitAllotments)],
            Governments = [.. bundles.SelectMany(bundle => bundle.Governments)],
            GovernmentReserves = [.. bundles.SelectMany(bundle => bundle.GovernmentReserves)],
            GovernmentIssued = [.. bundles.SelectMany(bundle => bundle.GovernmentIssued)],
            CashMovements = [.. bundles.SelectMany(bundle => bundle.CashMovements)],
            Compliances = [.. bundles.SelectMany(bundle => bundle.Compliances)],
            Fines = [.. bundles.SelectMany(bundle => bundle.Fines)],
            Reconciled = [.. bundles.SelectMany(bundle => bundle.Reconciled)],
            SurrenderInstructions = [.. bundles.SelectMany(bundle => bundle.SurrenderInstructions)],
            JournalTrades = [.. bundles.SelectMany(bundle => bundle.JournalTrades)],
            Exchanges = [.. bundles.SelectMany(bundle => bundle.Exchanges)],
            OrderBooks = [.. bundles.SelectMany(bundle => bundle.OrderBooks)],
            Orders = [.. bundles.SelectMany(bundle => bundle.Orders)],
            BookTrades = [.. bundles.SelectMany(bundle => bundle.BookTrades)],
            OtcOffers = [.. bundles.SelectMany(bundle => bundle.OtcOffers)],
            Auctions = [.. bundles.SelectMany(bundle => bundle.Auctions)],
            AuctionLots = [.. bundles.SelectMany(bundle => bundle.AuctionLots)],
            AuctionBids = [.. bundles.SelectMany(bundle => bundle.AuctionBids)],
            AuctionResults = [.. bundles.SelectMany(bundle => bundle.AuctionResults)],
            AuctionAwards = [.. bundles.SelectMany(bundle => bundle.AuctionAwards)],
            AuctionRejectedBids = [.. bundles.SelectMany(bundle => bundle.AuctionRejectedBids)],
            Clock = first.Clock,
            Bots = first.Bots,
            BotUnits = first.BotUnits,
            BotTriggerTimes = first.BotTriggerTimes,
            BotTriggerDone = first.BotTriggerDone,
            BotBidSections = first.BotBidSections,
        };
    }

    /// <summary>One system's rows, built the way a whole single-system run used to be built.</summary>
    private static SavedRun ToSavedRun(
        Guid id,
        SystemSnapshot system,
        IReadOnlyList<PlayerSnapshot> players,
        ClockSnapshot clock,
        BotsSnapshot? bots)
    {
        int systemId = system.TradingSystem.Id;
        ParametersSnapshot parameters = system.TradingSystem.Parameters;

        return new SavedRun
        {
            TradingSystems =
            [
                new TradingSystemRecord
                {
                    SimulationId = id,
                    TradingSystemId = systemId,
                    Name = system.TradingSystem.Name,
                },
            ],
            Parameters =
            [
                new ParametersRecord
                {
                    SimulationId = id,
                    TradingSystemId = systemId,
                    Cap = parameters.Cap,
                    AnnualCapReductionRate = parameters.AnnualCapReductionRate,
                    FreeAllocationShare = parameters.FreeAllocationShare,
                    Years = parameters.Years,
                    OffsetUsageLimit = parameters.OffsetUsageLimit,
                    BankingLimit = parameters.BankingLimit,
                    PenaltyPerTonne = parameters.PenaltyPerTonne,
                    PenaltyAllowanceDebit = parameters.PenaltyAllowanceDebit,
                    AuctionFloorPrice = parameters.AuctionFloorPrice,
                    AuctionCeilingPrice = parameters.AuctionCeilingPrice,
                    AuctionsPerYear = parameters.AuctionsPerYear,
                    YearLength = parameters.YearLength,
                    AuctionDuration = parameters.AuctionDuration,
                    VolatilityBand = parameters.VolatilityBand,
            GovernmentReserveToAuctionPercent = parameters.GovernmentReserveToAuctionPercent,
            ForwardVintageShare = parameters.ForwardVintageShare,
            ExchangeAccess = parameters.ExchangeAccess,
            OtcAccess = parameters.OtcAccess,
            LeaderboardVisible = parameters.LeaderboardVisible,
            AiTradeAssistance = parameters.AiTradeAssistance,
            AiDifficulty = parameters.AiDifficulty,
            AutomaticSurrender = parameters.AutomaticSurrender,
            UnlimitedBanking = parameters.UnlimitedBanking,
            CarbonPenaltyMultiplier = parameters.CarbonPenaltyMultiplier,
            MarketOrderVariationLimit = parameters.MarketOrderVariationLimit,
            FreeAllocationShareByYear = parameters.FreeAllocationShareByYear is { Count: > 0 } shares ? [.. shares] : null,
            EmissionVariationRange = parameters.EmissionVariationRange,
            LinearCapReduction = parameters.LinearCapReduction,
            ForwardVintageShares = parameters.ForwardVintageShares is { Count: > 0 } forward ? [.. forward] : null,
            AutomaticBanking = parameters.AutomaticBanking,
            UnlimitedBudget = parameters.UnlimitedBudget,
            CurrencyCode = parameters.CurrencyCode,
            CurrencySymbol = parameters.CurrencySymbol,
            OffsetCarryOverLimit = parameters.OffsetCarryOverLimit,
            GovernmentReservePercent = parameters.GovernmentReservePercent,
            OffsetsFromOtherSystemsLimit = parameters.OffsetsFromOtherSystemsLimit,
                    OverdraftInterestRate = parameters.OverdraftInterestRate,
                },
            ],
            BausGrowth =
            [
                .. parameters.BausGrowthBySector.Select(
                    (growth, index) => new BausGrowthRecord
                    {
                        SimulationId = id,
                        TradingSystemId = systemId,
                        BausGrowthId = index + 1,
                        Sector = growth.Sector,
                        MinAnnualRate = growth.MinAnnualRate,
                        MaxAnnualRate = growth.MaxAnnualRate,
                    }),
            ],
            Sectors =
            [
                .. system.Sectors.Select(
                    sector => new SectorRecord { SimulationId = id, TradingSystemId = systemId,
                        Name = sector.Name,
                        EmissionShare = sector.EmissionShare,
                        FreeAllocationShare = sector.FreeAllocationShare,
                        EmissionVariationRange = sector.EmissionVariationRange,
                        IntensityBenchmark = sector.IntensityBenchmark,
                        AiShare = sector.AiShare,
                        AiDifficulty = sector.AiDifficulty,
                    }),
            ],
            AbatementMenu =
            [
                .. system.Sectors.SelectMany(
                    sector => sector.AbatementMenu.Select(
                        (entry, index) => new AbatementMenuRecord { SimulationId = id, TradingSystemId = systemId,
                            Sector = sector.Name,
                            Code = entry.Code,
                            Ordinal = index,
                            Name = entry.Name,
                            AnnualReductionShare = entry.AnnualReductionShare,
                            UpfrontCostPerTonne = entry.UpfrontCostPerTonne,
                            AnnualNetRevenuePerTonne = entry.AnnualNetRevenuePerTonne,
                            ImplementationYears = entry.ImplementationYears,
                            LifetimeYears = entry.LifetimeYears,
                        })),
            ],
            Players =
            [
                .. players.Select(
                    player => new PlayerRecord
                    {
                        SimulationId = id,
                        PlayerId = player.Id,
                        Name = player.Name,
                        Kind = player.Kind,
                    }),
            ],
            Companies =
            [
                .. system.Companies.Select(
                    company => new CompanyRecord { SimulationId = id, TradingSystemId = systemId,
                        CompanyId = company.Id,
                        Name = company.Name,
                        Sector = company.SectorName,
                        OwnerPlayerId = company.OwnerPlayerId,
                        Capital = company.Capital,
                        EscrowedCash = company.EscrowedCash,
                        OverdraftLimit = company.OverdraftLimit,
                    }),
            ],
            Units =
            [
                .. system.Units.Select(
                    unit => new UnitRecord
                    {
                        SimulationId = id,
                        UnitId = unit.Id,
                        Name = unit.Name,
                        CompanyId = unit.CompanyId,
                        BaselineEmissions = unit.BaselineEmissions,
                        NormalOperatingProfit = unit.NormalOperatingProfit,
                        AutoTrade = unit.AutoTrade,
                        MaximumAbatementShare = unit.MaximumAbatementShare,
                        AllocationFactor = unit.AllocationFactor,
                        AllowReimplement = unit.AllowReimplement,
                        AnnualOutput = unit.AnnualOutput,
                    }),
            ],
            AbatementOptions =
            [
                .. system.Units.SelectMany(
                    unit => unit.AbatementOptions.Select(
                        (option, index) => new AbatementOptionRecord
                        {
                            SimulationId = id,
                            UnitId = unit.Id,
                            Code = option.Code,
                            Ordinal = index,
                            Name = option.Name,
                            UpfrontCost = option.UpfrontCost,
                            AnnualReduction = option.AnnualReduction,
                            ImplementationYears = option.ImplementationYears,
                            LifetimeYears = option.LifetimeYears,
                            AnnualNetRevenue = option.AnnualNetRevenue,
                        })),
            ],
            AllocationYears =
            [
                .. system.Allocation.Caps.Select(
                    (cap, index) => new AllocationYearRecord { SimulationId = id, TradingSystemId = systemId,
                        Year = index + 1,
                        Cap = cap,
                        FreeAllocation = system.Allocation.FreeAllocation[index],
                    }),
            ],
            UnitAllocations =
            [
                .. system.Allocation.Units.Select(
                    unit => new UnitAllocationRecord
                    {
                        SimulationId = id,
                        UnitId = unit.UnitId,
                        BausGrowth = unit.BausGrowth,
                    }),
            ],
            UnitAllocationYears =
            [
                .. system.Allocation.Units.SelectMany(
                    unit => unit.FreeAllocation.Select(
                        (free, index) => new UnitAllocationYearRecord
                        {
                            SimulationId = id,
                            UnitId = unit.UnitId,
                            Year = index + 1,
                            FreeAllocation = free,
                            BausEmissions = unit.BausEmissions[index],
                            OffsetSupply = unit.OffsetSupply is { Count: > 0 } offsets ? offsets[index] : 0m,
                        })),
            ],
            ImplementedAbatements =
            [
                .. system.Abatements.Projects.Select(
                    project => new ImplementedAbatementRecord
                    {
                        SimulationId = id,
                        UnitId = project.UnitId,
                        OptionIndex = project.OptionIndex,
                        OptionCode = project.OptionCode,
                        ImplementedIn = project.ImplementedIn,
                        OperatingFromYear = project.OperatingFromYear,
                        ExpiresAfterYear = project.ExpiresAfterYear,
                        StartsAt = project.StartsAt,
                    }),
            ],
            Shutdowns =
            [
                .. system.Abatements.Shutdowns.Select(
                    shutdown => new ShutdownRecord
                    {
                        SimulationId = id,
                        UnitId = shutdown.UnitId,
                        Year = shutdown.Year,
                    }),
            ],
            LedgerAvailable =
            [
                .. system.Ledger.Available.Select(
                    balance => new LedgerAvailableRecord
                    {
                        SimulationId = id,
                        CompanyId = balance.CompanyId,
                        ProductKind = balance.Product.Kind,
                        Vintage = balance.Product.Vintage,
                        OriginSystemId = balance.OriginSystemId,
                        Volume = balance.Volume,
                    }),
            ],
            LedgerEscrowed =
            [
                .. system.Ledger.Escrowed.Select(
                    balance => new LedgerEscrowedRecord
                    {
                        SimulationId = id,
                        CompanyId = balance.CompanyId,
                        ProductKind = balance.Product.Kind,
                        Vintage = balance.Product.Vintage,
                        OriginSystemId = balance.OriginSystemId,
                        Volume = balance.Volume,
                    }),
            ],
            LedgerGrantedYears =
            [
                .. system.Ledger.GrantedYears.Select(
                    year => new LedgerGrantedYearRecord { SimulationId = id, TradingSystemId = systemId, Year = year }),
            ],
            UnitAllotments =
            [
                .. (system.Allotments?.Rows ?? []).Select(
                    allotment => new UnitAllotmentRecord
                    {
                        SimulationId = id,
                        UnitId = allotment.UnitId,
                        ProductKind = allotment.Product.Kind,
                        Vintage = allotment.Product.Vintage,
                        Volume = allotment.Volume,
                    }),
            ],
            Governments =
            [
                new GovernmentRecord
                {
                    SimulationId = id,
                    TradingSystemId = systemId,
                    Revenue = system.Government.Revenue,
                    HasIssued = system.Government.HasIssued,
                },
            ],
            GovernmentReserves =
            [
                .. system.Government.Reserve.Select(
                    vintage => new GovernmentReserveRecord { SimulationId = id, TradingSystemId = systemId,
                        Vintage = vintage.Vintage,
                        Volume = vintage.Volume,
                    }),
            ],
            GovernmentIssued =
            [
                .. system.Government.IssuedVolumes.Select(
                    vintage => new GovernmentIssuedRecord { SimulationId = id, TradingSystemId = systemId,
                        Vintage = vintage.Vintage,
                        Volume = vintage.Volume,
                    }),
            ],
            CashMovements =
            [
                .. system.Cash.Movements.Select(
                    movement => new CashMovementRecord { SimulationId = id, TradingSystemId = systemId,
                        Sequence = movement.Sequence,
                        Year = movement.Year,
                        CompanyId = movement.CompanyId,
                        Category = movement.Category,
                        Amount = movement.Amount,
                        Description = movement.Description,
                    }),
            ],
            Compliances =
            [
                .. system.Compliance.Results.Select(
                    result => new CompanyComplianceRecord
                    {
                        SimulationId = id,
                        Year = result.Year,
                        CompanyId = result.CompanyId,
                        Obligation = result.Obligation,
                        OffsetsSurrendered = result.OffsetsSurrendered,
                        AllowancesSurrendered = result.AllowancesSurrendered,
                        Banked = result.Banked,
                        Forfeited = result.Forfeited,
                        Shortfall = result.Shortfall,
                        PenaltyCash = result.PenaltyCash,
                        PenaltyAllowanceDebit = result.PenaltyAllowanceDebit,
                        OffsetsForfeited = result.OffsetsForfeited,
                        OffsetsFromOtherSystems = result.OffsetsFromOtherSystems,
                    }),
            ],
            Fines =
            [
                .. system.Compliance.Fines.Select(
                    fine => new FineRecord { SimulationId = id, TradingSystemId = systemId,
                        FineId = fine.Id,
                        UnitId = fine.UnitId,
                        CompanyId = fine.CompanyId,
                        Amount = fine.Amount,
                        Description = fine.Description,
                        Year = fine.Year,
                    }),
            ],
            Reconciled =
            [
                .. system.Compliance.Reconciled.Select(
                    reconciled => new ReconciledCompanyYearRecord
                    {
                        SimulationId = id,
                        CompanyId = reconciled.CompanyId,
                        Year = reconciled.Year,
                    }),
            ],
            SurrenderInstructions =
            [
                .. (system.Compliance.Instructions ?? []).Select(
                    instruction => new SurrenderInstructionRecord
                    {
                        SimulationId = id,
                        CompanyId = instruction.CompanyId,
                        Year = instruction.Year,
                        Allowances = instruction.Allowances,
                        Offsets = instruction.Offsets,
                        Bank = instruction.Bank,
                    }),
            ],
            JournalTrades =
            [
                .. system.Journal.Trades.Select(
                    trade => new JournalTradeRecord { SimulationId = id, TradingSystemId = systemId,
                        Sequence = trade.Sequence,
                        Year = trade.Year,
                        Channel = trade.Channel,
                        ProductKind = trade.Product.Kind,
                        Vintage = trade.Product.Vintage,
                        Price = trade.Price,
                        Volume = trade.Volume,
                        BuyerCompanyId = trade.BuyerCompanyId,
                        SellerCompanyId = trade.SellerCompanyId,
                        AtYearOffset = trade.AtYearOffset,
                    }),
            ],
            Exchanges =
            [
                new ExchangeRecord
                {
                    SimulationId = id,
                    TradingSystemId = systemId,
                    LastOrderId = system.Exchange.LastOrderId,
                },
            ],
            OrderBooks =
            [
                .. system.Exchange.Books.Select(
                    book => new OrderBookRecord { SimulationId = id, TradingSystemId = systemId,
                        ProductKind = book.Product.Kind,
                        Vintage = book.Product.Vintage,
                        LastTradePrice = book.LastTradePrice,
                    }),
            ],
            Orders =
            [
                .. system.Exchange.Books.SelectMany(
                    book => book.RestingOrders.Concat(book.ClosedOrders).Select(
                        order => new OrderRecord { SimulationId = id, TradingSystemId = systemId,
                            OrderId = order.Id,
                            Year = order.Year,
                            UnitId = order.UnitId,
                            CompanyId = order.CompanyId,
                            ProductKind = order.Product.Kind,
                            Vintage = order.Product.Vintage,
                            Side = order.Side,
                            Kind = order.Kind,
                            FillPolicy = order.FillPolicy,
                            Volume = order.Volume,
                            Price = order.Price,
                            StopPrice = order.StopPrice,
                            FilledVolume = order.FilledVolume,
                            Status = order.Status,
                            EscrowedCash = order.EscrowedCash,
                        })),
            ],
            BookTrades =
            [
                .. system.Exchange.Books.SelectMany(
                    book => book.Trades.Select(
                        trade => new BookTradeRecord { SimulationId = id, TradingSystemId = systemId,
                            ProductKind = trade.Product.Kind,
                            Vintage = trade.Product.Vintage,
                            Sequence = trade.Sequence,
                            BuyOrderId = trade.BuyOrderId,
                            SellOrderId = trade.SellOrderId,
                            Price = trade.Price,
                            Volume = trade.Volume,
                        })),
            ],
            OtcOffers =
            [
                .. system.Otc.Offers.Select(
                    offer => new OtcOfferRecord { SimulationId = id, TradingSystemId = systemId,
                        OfferId = offer.Id,
                        SellerUnitId = offer.SellerUnitId,
                        BuyerUnitId = offer.BuyerUnitId,
                        ProductKind = offer.Product.Kind,
                        Vintage = offer.Product.Vintage,
                        Price = offer.Price,
                        Volume = offer.Volume,
                        State = offer.State,
                        Year = offer.Year,
                        GroupId = offer.GroupId,
                    }),
            ],
            Auctions =
            [
                .. system.Auctions.Auctions.Select(
                    auction => new AuctionRecord { SimulationId = id, TradingSystemId = systemId,
                        Year = auction.Year,
                        Sequence = auction.Sequence,
                        IsCleared = auction.IsCleared,
                        UnsoldVolume = auction.UnsoldVolume,
                    }),
            ],
            AuctionLots =
            [
                .. system.Auctions.Auctions.SelectMany(
                    auction => auction.Lots.Select(
                        lot => new AuctionLotRecord { SimulationId = id, TradingSystemId = systemId,
                            Year = auction.Year,
                            Sequence = auction.Sequence,
                            Vintage = lot.Vintage,
                            Volume = lot.Volume,
                            IsForward = lot.IsForward,
                        })),
            ],
            AuctionBids =
            [
                .. system.Auctions.Auctions.SelectMany(
                    auction => auction.Bids.Select(
                        bid => new AuctionBidRecord { SimulationId = id, TradingSystemId = systemId,
                            Year = auction.Year,
                            Sequence = auction.Sequence,
                            BidId = bid.Id,
                            UnitId = bid.UnitId,
                            CompanyId = bid.CompanyId,
                            Vintage = bid.Vintage,
                            Price = bid.Price,
                            Volume = bid.Volume,
                            Won = bid.Won,
                        })),
            ],
            AuctionResults =
            [
                .. system.Auctions.Auctions.SelectMany(
                    auction => auction.Results.Select(
                        result => new AuctionResultRecord { SimulationId = id, TradingSystemId = systemId,
                            Year = auction.Year,
                            Sequence = auction.Sequence,
                            Vintage = result.Vintage,
                            OfferedVolume = result.OfferedVolume,
                            ClearingPrice = result.ClearingPrice,
                        })),
            ],
            AuctionAwards =
            [
                .. system.Auctions.Auctions.SelectMany(
                    auction => auction.Results.SelectMany(
                        result => result.Awards.Select(
                            award => new AuctionAwardRecord { SimulationId = id, TradingSystemId = systemId,
                                Year = auction.Year,
                                Sequence = auction.Sequence,
                                Vintage = result.Vintage,
                                BidId = award.BidId,
                                Volume = award.Volume,
                                Cost = award.Cost,
                            }))),
            ],
            AuctionRejectedBids =
            [
                .. system.Auctions.Auctions.SelectMany(
                    auction => auction.Results.SelectMany(
                        result => result.RejectedBidIds.Select(
                            bidId => new AuctionRejectedBidRecord { SimulationId = id, TradingSystemId = systemId,
                                Year = auction.Year,
                                Sequence = auction.Sequence,
                                Vintage = result.Vintage,
                                BidId = bidId,
                            }))),
            ],
            Clock = new ClockRecord
            {
                SimulationId = id,
                State = clock.State,
                CurrentYear = clock.CurrentYear,
                Elapsed = clock.Elapsed,
                RunningSince = clock.RunningSince,
                HaltAt = clock.HaltAt,
                OpenNoticedThrough = clock.OpenNoticedThrough,
                OpenedThrough = clock.OpenedThrough,
                CloseNoticedThrough = clock.CloseNoticedThrough,
                ClosedThrough = clock.ClosedThrough,
                HaltedForYearEnd = clock.HaltedForYearEnd,
                PauseAfterAuction = clock.PauseAfterAuction,
                AuctionNotice = clock.AuctionNotice,
                ResumeAt = clock.ResumeAt,
                AutoResumeAfterAuction = clock.AutoResumeAfterAuction,
            },
            Bots = [.. BotRecords(id, bots)],
            BotUnits =
            [
                .. bots?.Bots.SelectMany(
                    (bot, index) => bot.UnitIds.Select(
                        unitId => new BotUnitRecord
                        {
                            SimulationId = id,
                            BotId = index + 1,
                            UnitId = unitId,
                        })) ?? [],
            ],
            BotTriggerTimes =
            [
                .. bots?.Bots.SelectMany(
                    (bot, index) => bot.TriggerTimes.Select(
                        time => new BotTriggerTimeRecord
                        {
                            SimulationId = id,
                            BotId = index + 1,
                            Trigger = time.Trigger,
                            AtFractionOfYear = time.AtFractionOfYear,
                        })) ?? [],
            ],
            BotTriggerDone =
            [
                .. bots?.Bots.SelectMany(
                    (bot, index) => bot.Done.Select(
                        done => new BotTriggerDoneRecord
                        {
                            SimulationId = id,
                            BotId = index + 1,
                            Year = done.Year,
                            Trigger = done.Trigger,
                        })) ?? [],
            ],
            BotBidSections =
            [
                .. bots?.Bots.SelectMany(
                    (bot, index) => bot.BidIn.Select(
                        section => new BotBidSectionRecord
                        {
                            SimulationId = id,
                            BotId = index + 1,
                            Year = section.Year,
                            Section = section.Section,
                        })) ?? [],
            ],
        };
    }
}
