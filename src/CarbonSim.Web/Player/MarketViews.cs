using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Simulations;

namespace CarbonSim.Web.Player;

/// <summary>The auctions, order books, trades and offers of a run, as one company's screens show them.</summary>
internal static class MarketViews
{
    private const int RecentTradeCount = 10;
    private const int HistoryCount = 25;

    // A person places few orders; this only keeps a company on AutoTrade from swamping the dashboard.
    private const int OrderHistoryCount = 200;
    private const int BookLevels = 5;

    public static List<AuctionView> BuildAuctions(HostedRun run, Company company) =>
    [
        .. run.MarketsOf(company).Auctions.Auctions
            .Where(auction => HasStarted(run, auction))
            .Select(auction => BuildAuction(auction, company)),
    ];

    /// <summary>An auction belongs on the history screen once its section of the year is under way.</summary>
    private static bool HasStarted(HostedRun run, Auction auction)
    {
        int year = run.Simulation.CurrentYear;

        return auction.Year < year || (auction.Year == year && auction.Sequence <= run.Clock.CurrentAuction);
    }

    public static AuctionView BuildAuction(Auction auction, Company company)
    {
        IEnumerable<AuctionAward> awards = auction.Results.SelectMany(result => result.Awards);
        List<MyBidView> myBids = [];

        foreach (AuctionBid bid in auction.Bids.Where(bid => ReferenceEquals(bid.Unit.Company, company)))
        {
            AuctionAward? award = awards.FirstOrDefault(candidate => ReferenceEquals(candidate.Bid, bid));

            myBids.Add(new MyBidView(bid.Vintage, bid.Price, bid.Volume, award?.Volume ?? 0m, award?.Cost ?? 0m, bid.Id));
        }

        List<AuctionAwardView> myAwards = [];

        foreach (AuctionResult result in auction.Results)
        {
            foreach (AuctionAward award in result.Awards.Where(award => ReferenceEquals(award.Bid.Unit.Company, company)))
            {
                myAwards.Add(new AuctionAwardView(result.Vintage, award.Volume, result.ClearingPrice ?? 0m, award.Cost));
            }
        }

        decimal? clearingPrice = auction.Results.FirstOrDefault(result => result.VolumeSold > 0m)?.ClearingPrice;

        return new AuctionView(
            auction.Year,
            auction.Sequence,
            auction.IsCleared,
            auction.OfferedVolume,
            auction.UnsoldVolume,
            clearingPrice,
            auction.Results.Sum(result => result.VolumeSold),
            [.. auction.Lots.Select(lot => new AuctionLotView(lot.Vintage, lot.Volume, lot.IsForward))],
            myBids,
            myAwards)
        {
            BidCount = auction.IsCleared ? auction.Bids.Count : null,
        };
    }

    public static decimal AuctionableForYear(HostedRun run, Company company, int year)
    {
        return run.MarketsOf(company).Auctions.Auctions.Where(auction => auction.Year == year).Sum(auction => auction.OfferedVolume);
    }

    /// <summary>
    /// One entry per tradable product, whether or not it has traded yet. A product with no book is
    /// shown at the auction floor, which is the price every book's volatility band is anchored to,
    /// so the exchange screen lists its vintages and offsets from the moment the year opens.
    /// </summary>
    public static List<ProductBookView> BuildBooks(
        ISystemScope simulation,
        HostedRun run,
        Company company,
        IReadOnlyList<ProductView> tradable)
    {
        List<ProductBookView> books = [];
        int system = simulation.TradingSystem.Id;
        decimal floor = simulation.Rules.AuctionFloorPrice;

        foreach (ProductView view in tradable)
        {
            Product product = ToProduct(view);
            OrderBook? book = run.MarketsOf(company).Exchange.Products.Contains(product) ? run.MarketsOf(company).Exchange.Book(product) : null;
            (decimal bandFloor, decimal bandCeiling) = run.MarketsOf(company).Exchange.BandFor(product);

            // The top of the book, the tape and the candles are the same for every player, so each
            // is built once per change; only a player's own resting orders are cut per player. The
            // levels add every order at a price together: a book is read by price, not by order, and
            // the earlier take of the first twelve orders hid the selling side of a busy book
            // entirely.
            BookLevelsView levels = run.Shared(
                $"book-levels:{system}:{view.Key}",
                () => new BookLevelsView(Levels(book, OrderSide.Buy), Levels(book, OrderSide.Sell)));

            List<OrderView> myOrders =
            [
                .. (book?.OpenOrders ?? []).Where(order => ReferenceEquals(order.Company, company)).Select(ToView),
            ];

            IReadOnlyList<MarketTrade> recentTrades = run.Shared(
                $"book-trades:{system}:{view.Key}",
                () => (IReadOnlyList<MarketTrade>)
                [
                    .. simulation.Journal.Trades
                        .Where(trade => trade.Channel == TradeChannel.Exchange && trade.Product == product)
                        .TakeLast(RecentTradeCount),
                ]);
            IReadOnlyList<TradeRow> recent =
                [.. recentTrades.Reverse().Select(trade => ToRow(trade, company))];
            LastTrades last = run.Shared($"last-trades:{system}:{view.Key}", () => LastTradesOf(simulation, product));
            BookActivity activity = run.Shared($"book-activity:{system}:{view.Key}", () => ActivityOf(book));

            books.Add(new ProductBookView(
                view,
                view.Key,
                book?.BestBid,
                book?.BestOffer,
                book?.LastTradePrice ?? floor,
                bandFloor,
                bandCeiling,
                levels.Bids,
                levels.Asks,
                myOrders,
                recent,
                run.Shared($"book-prices:{system}:{view.Key}", () => MonthPrices(simulation, product)))
            {
                OtcLastTrade = last.Otc,
                MarketLastTrade = last.Market,
                OrdersAccepted = activity.OrdersAccepted,
                TotalVolume = activity.TotalVolume,
                OtcBestBid = run.MarketsOf(company).Otc.BestBidFor(product, company),
                AuctionPrices = AuctionPricesOf(run.MarketsOf(company).Auctions, view),
            });
        }

        return books;
    }

    /// <summary>The best prices on one side of a book, best first, with everything resting at each.</summary>
    private static IReadOnlyList<BookLevelView> Levels(OrderBook? book, OrderSide side)
    {
        IEnumerable<IGrouping<decimal, Order>> levels = (book?.OpenOrders ?? [])
            .Where(order => order.Side == side && order.Price is not null)
            .GroupBy(order => order.Price!.Value);

        levels = side == OrderSide.Buy ? levels.OrderByDescending(level => level.Key) : levels.OrderBy(level => level.Key);

        return [.. levels.Take(BookLevels).Select(level => new BookLevelView(level.Key, level.Sum(order => order.Volume - order.FilledVolume)))];
    }

    /// <summary>How many orders a book has taken and how much it has traded, over the whole run.</summary>
    private sealed record BookActivity(int OrdersAccepted, decimal TotalVolume);

    /// <summary>
    /// The book keeps its trades and its resting orders, not every order it was ever sent, so the
    /// orders it took are the ones that traded and the ones still resting. Assumption: an order
    /// withdrawn before it traded is not counted, because nothing in the book remembers it.
    /// </summary>
    private static BookActivity ActivityOf(OrderBook? book)
    {
        if (book is null)
        {
            return new BookActivity(0, 0m);
        }

        HashSet<long> orders = [.. book.Trades.SelectMany(trade => new[] { trade.BuyOrderId, trade.SellOrderId })];
        orders.UnionWith(book.OpenOrders.Select(order => order.Id));

        return new BookActivity(orders.Count, book.Trades.Sum(trade => trade.Volume));
    }

    /// <summary>A product's latest OTC deal and its latest deal in either secondary market.</summary>
    private sealed record LastTrades(decimal? Otc, decimal? Market);

    private static LastTrades LastTradesOf(ISystemScope simulation, Product product)
    {
        MarketTrade? otc = simulation.Journal.Trades.LastOrDefault(trade => trade.Channel == TradeChannel.Otc && trade.Product == product);
        MarketTrade? market = simulation.Journal.Trades.LastOrDefault(trade =>
            trade.Channel is TradeChannel.Exchange or TradeChannel.Otc && trade.Product == product);

        return new LastTrades(otc?.Price, market?.Price);
    }

    private static List<PeriodPriceView> MonthPrices(ISystemScope simulation, Product product) =>
    [
        .. simulation.Journal.Trades
            .Where(trade => trade.Channel == TradeChannel.Exchange && trade.Product == product)
            .GroupBy(trade => (trade.Year, Month: CarbonSim.Web.Components.Shared.Display.MonthOf(trade.AtYearOffset, simulation.Rules.YearLength)))
            .OrderBy(group => group.Key.Year)
            .ThenBy(group => group.Key.Month)
            .Select(group => new PeriodPriceView(
                group.Key.Year,
                group.Key.Month,
                group.First().Price,
                group.Max(trade => trade.Price),
                group.Min(trade => trade.Price),
                group.Last().Price,
                group.Sum(trade => trade.Volume))),
    ];

    private static AuctionPriceSummaryView? AuctionPricesOf(AuctionSchedule auctions, ProductView product) =>
        !product.IsOffset && auctions.PricesFor(product.Vintage) is { } prices
            ? new AuctionPriceSummaryView(prices.Low, prices.Cleared, prices.High, prices.Average)
            : null;

    public static List<OtcOfferView> BuildOffersToAnswer(HostedRun run, Company company) =>
    [
        .. run.MarketsOf(company).Otc.Pending
            .Where(offer => ReferenceEquals(offer.Buyer.Company, company))
            .Select(offer => ToView(offer, company)),
    ];

    public static List<OtcOfferView> BuildMyOffers(HostedRun run, Company company) =>
    [
        .. run.MarketsOf(company).Otc.Offers
            .Where(offer => ReferenceEquals(offer.Seller.Company, company))
            .TakeLast(HistoryCount)
            .Reverse()
            .Select(offer => ToView(offer, company)),
    ];

    public static List<OtcOfferView> BuildMissedOffers(HostedRun run, Company company) =>
    [
        .. run.MarketsOf(company).Otc.Offers
            .Where(offer => ReferenceEquals(offer.Buyer.Company, company) && offer.State == OtcOfferState.Missed)
            // A copy missed because another of the company's own units took the offer is left out:
            // the company did not miss it.
            .Where(offer => offer.State != OtcOfferState.Missed || !run.MarketsOf(company).Otc.Offers.Any(taken =>
                taken.GroupId == offer.GroupId && taken.State == OtcOfferState.Accepted && ReferenceEquals(taken.Buyer.Company, company)))
            .TakeLast(HistoryCount)
            .Reverse()
            .Select(offer => ToView(offer, company)),
    ];

    /// <summary>
    /// The company's orders on the exchange and its OTC offers, newest year first. Assumption: the two
    /// markets number their orders apart and neither stamps a time, so inside a year the exchange's
    /// orders come first, then the OTC ones, each newest first. A buyer's OTC row appears once the
    /// offer is accepted: until then it is the seller's order, and the OTC screen is where it is answered.
    /// </summary>
    public static IReadOnlyList<OrderHistoryView> BuildMyOrders(HostedRun run, Company company) =>
        run.Shared(
            $"my-orders:{company.Name}",
            () => (IReadOnlyList<OrderHistoryView>)
            [
                .. run.MarketsOf(company).Exchange.HistoryOf(company)
                    .Reverse()
                    .Select(ToHistoryRow)
                    .Concat(run.MarketsOf(company).Otc.Offers
                        .Where(offer => ReferenceEquals(offer.Seller.Company, company)
                            || (ReferenceEquals(offer.Buyer.Company, company) && offer.State == OtcOfferState.Accepted))
                        .Reverse()
                        .Select(offer => ToHistoryRow(offer, company)))
                    .OrderByDescending(row => row.Year)
                    .Take(OrderHistoryCount),
            ]);

    private static OrderHistoryView ToHistoryRow(OrderHistoryEntry entry) => new(
        entry.Order.Year,
        ToView(entry.Order.Product),
        entry.Order.Kind.ToString(),
        entry.Order.Side.ToString(),
        entry.Order.FillPolicy.ToString(),
        entry.Order.Price ?? entry.Order.StopPrice,
        entry.Order.Volume,
        entry.Consideration,
        entry.Order.FilledVolume,
        entry.Order.Status.ToString(),
        string.Join(", ", entry.Counterparties.Select(company => company.Name)));

    /// <summary>An OTC offer as an order: its whole volume or nothing, at the price named.</summary>
    private static OrderHistoryView ToHistoryRow(OtcOffer offer, Company company)
    {
        bool selling = ReferenceEquals(offer.Seller.Company, company);
        bool done = offer.State == OtcOfferState.Accepted;

        return new OrderHistoryView(
            offer.Year,
            ToView(offer.Product),
            "Otc",
            selling ? nameof(OrderSide.Sell) : nameof(OrderSide.Buy),
            nameof(FillPolicy.FillOrKill),
            offer.Price,
            offer.Volume,
            done ? offer.Consideration : 0m,
            done ? offer.Volume : 0m,
            offer.State.ToString(),
            selling ? offer.Buyer.Company.Name : offer.Seller.Company.Name);
    }

    private static OrderView ToView(Order order) => new(
        order.Id,
        order.Unit.Id,
        order.Product.IsOffset ? "Offset" : $"Vintage {order.Product.Vintage}",
        order.Side.ToString(),
        order.Kind.ToString(),
        order.Volume,
        order.FilledVolume,
        order.Price,
        order.StopPrice,
        order.Status.ToString());

    private static TradeRow ToRow(MarketTrade trade, Company company) => new(
        trade.Year,
        trade.Channel.ToString(),
        trade.Product.IsOffset ? "Offset" : $"Vintage {trade.Product.Vintage}",
        trade.Price,
        trade.Volume,
        trade.Buyer.Name,
        trade.Seller?.Name ?? string.Empty,
        ReferenceEquals(trade.Buyer, company) || ReferenceEquals(trade.Seller, company))
    {
        AtYearOffset = trade.AtYearOffset,
    };

    private static OtcOfferView ToView(OtcOffer offer, Company company) => new(
        offer.Id,
        offer.Seller.Name,
        offer.Buyer.Name,
        offer.Seller.Company.Name,
        offer.Buyer.Company.Name,
        ToView(offer.Product),
        offer.Price,
        offer.Volume,
        offer.Consideration,
        offer.State.ToString(),
        ReferenceEquals(offer.Buyer.Company, company),
        ReferenceEquals(offer.Seller.Company, company));

    private static ProductView ToView(Product product) =>
        product.IsOffset ? ProductView.Offset : ProductView.Allowance(product.Vintage);

    public static Product ToProduct(ProductView view) =>
        view.IsOffset ? Product.Offset : Product.Allowance(view.Vintage);
}
