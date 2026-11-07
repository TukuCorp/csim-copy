using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Market.Exchange;

/// <summary>
/// Hands out order numbers for a whole exchange. Ids have to be unique across products, not
/// only within a book, or cancelling by id would be ambiguous once several books are in use.
/// </summary>
internal sealed class OrderIds
{
    private long _last;

    /// <summary>The last number handed out, so a restored exchange carries on from it.</summary>
    internal long Last => _last;

    /// <summary>Puts the counter back where a snapshot found it.</summary>
    internal void Restore(long last) => _last = last;

    public long Next() => ++_last;
}

/// <summary>
/// The continuous order book for one product. Orders are served on price and then on arrival,
/// trades happen at the resting order's price, and nothing can trade outside the volatility
/// band around the last trade: an offer that the market has moved away from simply sits there
/// until it is cancelled or the band comes back to it. Selling escrows the allowances, so the
/// same tonnes cannot be promised twice.
/// </summary>
public sealed class OrderBook
{
    private readonly ISystemScope _simulation;
    private readonly OrderIds _ids;
    private readonly List<Order> _resting = [];
    private readonly List<Order> _orders = [];
    private readonly List<Trade> _trades = [];

    internal OrderBook(ISystemScope simulation, Product product, decimal referencePrice, OrderIds ids)
    {
        _simulation = simulation;
        _ids = ids;
        Product = product;
        LastTradePrice = referencePrice;
    }

    public Product Product { get; }

    public decimal VolatilityBand => _simulation.Rules.VolatilityBand;

    /// <summary>The price of the last trade, or the reference price while nothing has traded.</summary>
    public decimal LastTradePrice { get; private set; }

    /// <summary>
    /// Sets the price the volatility band is anchored on, as a trade would. The band follows the
    /// exchange's own last trade only: the auction collar is a primary-market control and never
    /// moves it (glossary, Floor Price and Ceiling Price).
    /// </summary>
    public void Reanchor(decimal referencePrice)
    {
        if (referencePrice <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(referencePrice),
                referencePrice,
                "A book cannot be anchored on a price of zero or less.");
        }

        LastTradePrice = referencePrice;
    }

    public bool HasTraded => _trades.Count > 0;

    public IReadOnlyList<Trade> Trades => _trades;

    /// <summary>Every order the book has accepted, oldest first, however it ended.</summary>
    public IReadOnlyList<Order> Orders => _orders;

    /// <summary>A company's orders on this book, each with what it traded for and who was on the other side.</summary>
    public IReadOnlyList<OrderHistoryEntry> HistoryOf(Company company)
    {
        Dictionary<long, Order> orders = _orders.ToDictionary(order => order.Id);
        Dictionary<long, (decimal Consideration, List<Company> Counterparties)> done = [];

        foreach (Trade trade in _trades)
        {
            Record(trade.BuyOrderId, trade.SellOrderId, trade);
            Record(trade.SellOrderId, trade.BuyOrderId, trade);
        }

        return
        [
            .. _orders
                .Where(order => ReferenceEquals(order.Company, company))
                .Select(order => done.TryGetValue(order.Id, out (decimal Consideration, List<Company> Counterparties) traded)
                    ? new OrderHistoryEntry(order, traded.Consideration, traded.Counterparties)
                    : new OrderHistoryEntry(order, 0m, [])),
        ];

        void Record(long own, long other, Trade trade)
        {
            // A trade can name an order a save from before the book kept closed orders no longer has.
            if (!orders.TryGetValue(own, out Order? mine) || !ReferenceEquals(mine.Company, company))
            {
                return;
            }

            (decimal consideration, List<Company> counterparties) = done.GetValueOrDefault(own, (0m, []));

            if (orders.TryGetValue(other, out Order? theirs) && !counterparties.Contains(theirs.Company))
            {
                counterparties.Add(theirs.Company);
            }

            done[own] = (consideration + (trade.Price * trade.Volume), counterparties);
        }
    }

    public decimal BandFloor => LastTradePrice * (1m - VolatilityBand);

    public decimal BandCeiling => LastTradePrice * (1m + VolatilityBand);

    /// <summary>
    /// Brings a wanted price inside the band, to a whole cent the book will accept. Clamping to
    /// the band is not enough on its own: the band edges are a share of the last trade, so they
    /// carry more than two decimals (a floor of 81.8235), and rounding a price that sat just
    /// inside them to the cent can push it a fraction of a cent back outside. So a rounded price
    /// below the floor is taken up to the first whole cent at or above it, and one above the
    /// ceiling down to the last whole cent at or below it: whatever comes back, Validate takes it.
    /// </summary>
    public decimal FitToBand(decimal price)
    {
        decimal rounded = Math.Round(Math.Clamp(price, BandFloor, BandCeiling), 2, MidpointRounding.AwayFromZero);

        if (rounded < BandFloor)
        {
            rounded = Math.Ceiling(BandFloor * 100m) / 100m;
        }
        else if (rounded > BandCeiling)
        {
            rounded = Math.Floor(BandCeiling * 100m) / 100m;
        }

        return rounded;
    }

    public decimal? BestBid => _resting.Where(order => order.Side == OrderSide.Buy).Select(order => order.Price).Max();

    public decimal? BestOffer => _resting.Where(order => order.Side == OrderSide.Sell).Select(order => order.Price).Min();

    /// <summary>Resting orders in the order they would be served: buys high to low, then sells low to high.</summary>
    public IReadOnlyList<Order> OpenOrders =>
    [
        .. _resting
            .Where(order => order.Kind != OrderKind.StopLoss)
            .OrderBy(order => order.Side == OrderSide.Buy ? 0 : 1)
            .ThenBy(order => order.Side == OrderSide.Buy ? -order.Price!.Value : order.Price!.Value)
            .ThenBy(order => order.Id),
        .. _resting.Where(order => order.Kind == OrderKind.StopLoss).OrderBy(order => order.Id),
    ];

    /// <summary>
    /// Puts back the price the book last traded at, the orders still working on it and its
    /// trade tape. The resting orders go back with their filled volume, status and escrow
    /// exactly as they were: an order that is half served is still holding the money it
    /// promised for the other half, and a restore that forgot that would free cash that
    /// nobody spent.
    /// </summary>
    internal void Restore(OrderBookSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        LastTradePrice = snapshot.LastTradePrice;

        _resting.Clear();
        _resting.AddRange(snapshot.RestingOrders.Select(ToOrder));

        // A resting order is one object in both lists, so a fill after the restore shows in the history.
        _orders.Clear();
        _orders.AddRange(_resting.Concat(snapshot.ClosedOrders.Select(ToOrder)).OrderBy(order => order.Id));

        _trades.Clear();

        foreach (BookTradeSnapshot trade in snapshot.Trades)
        {
            _trades.Add(new Trade(
                trade.Sequence,
                trade.Product.ToProduct(),
                trade.BuyOrderId,
                trade.SellOrderId,
                trade.Price,
                trade.Volume));
        }
    }

    private Order ToOrder(OrderSnapshot order) => new(
        order.Id,
        _simulation.FindUnit(order.UnitId),
        Product,
        order.Side,
        order.Kind,
        order.FillPolicy,
        order.Volume,
        order.Price,
        order.StopPrice)
    {
        Year = order.Year,
        FilledVolume = order.FilledVolume,
        Status = order.Status,
        EscrowedCash = order.EscrowedCash,
    };

    /// <summary>Places an order: escrowing what it offers, matching what it can, resting the rest.</summary>
    public Order Submit(OrderRequest request)
    {
        Validate(request);

        if (!ReferenceEquals(request.Unit.Company.System, _simulation.TradingSystem))
        {
            throw new ArgumentException(
                $"Unit '{request.Unit.Name}' complies in trading system '{request.Unit.Company.System.Name}', so it cannot trade on this system's book.",
                nameof(request));
        }

        Unit unit = request.Unit;
        Order order = new(
            _ids.Next(),
            unit,
            request.Product,
            request.Side,
            request.Kind,
            request.FillPolicy,
            request.Volume,
            request.Price,
            request.StopPrice)
        {
            Year = _simulation.CurrentYear,
        };

        if (request.Side == OrderSide.Sell)
        {
            _simulation.Ledger.Escrow(unit.Company, request.Product, request.Volume);
        }
        else
        {
            // A buy promises money. A market order can trade anywhere inside its own limit, so it
            // sets aside the top of that; whatever is not spent comes back.
            decimal ceiling = request.Price ?? LastTradePrice * (1m + _simulation.Rules.MarketOrderBand);
            order.EscrowedCash = ceiling * request.Volume;
            _simulation.Cash.Escrow(unit.Company, order.EscrowedCash);
        }

        // Only now is it accepted: an order the company cannot back never reaches its history.
        _orders.Add(order);

        switch (request.Kind)
        {
            case OrderKind.StopLoss:
                _resting.Add(order);
                break;

            case OrderKind.Market:
                if (request.FillPolicy is FillPolicy.FillOrKill or FillPolicy.AllOrNone)
                {
                    // A market order never rests, so an all-or-none one that no single counterparty
                    // can take now is killed like a fill-or-kill (assumption: the original's stop
                    // and market orders are not documented beyond "all or nothing").
                    if (FillWhole(order, SpendCap(order)) is { } whole)
                    {
                        Execute(order, whole, whole.Price!.Value, order.Remaining);
                    }
                    else
                    {
                        Reject(order);
                    }

                    ReleaseUnusedCash(order);
                    break;
                }

                Match(order, limit: SpendCap(order));
                CancelRemainder(order);
                ReleaseUnusedCash(order);

                break;

            default:
                if (request.FillPolicy == FillPolicy.FillOrKill)
                {
                    if (FillWhole(order, order.Price) is { } whole)
                    {
                        Execute(order, whole, whole.Price!.Value, order.Remaining);
                    }
                    else
                    {
                        Reject(order);
                    }

                    ReleaseUnusedCash(order);
                    break;
                }

                if (request.FillPolicy == FillPolicy.AllOrNone)
                {
                    if (FillWhole(order, order.Price) is { } whole)
                    {
                        Execute(order, whole, whole.Price!.Value, order.Remaining);
                        ReleaseUnusedCash(order);
                    }
                    else if (order.Remaining > 0m)
                    {
                        // Nothing can take the lot yet, so it waits for somebody who can.
                        _resting.Add(order);
                    }

                    break;
                }

                Match(order, order.Price);

                if (request.FillPolicy is FillPolicy.FillOrKill or FillPolicy.ImmediateOrCancel)
                {
                    CancelRemainder(order);
                    ReleaseUnusedCash(order);
                }
                else if (order.Remaining > 0m && order.Status != OrderStatus.Cancelled)
                {
                    // It is working on the book, so it keeps its money set aside for the fill.
                    _resting.Add(order);
                }
                else
                {
                    ReleaseUnusedCash(order);
                }

                break;
        }

        // Stops are checked once the order in hand has finished, so a trigger can never take
        // liquidity away from the order being matched.
        CheckStops();

        return order;
    }

    /// <summary>Withdraws a resting order and hands back anything it had escrowed.</summary>
    public Order Cancel(Company company, long orderId)
    {
        ArgumentNullException.ThrowIfNull(company);

        Order order = _resting.FirstOrDefault(candidate => candidate.Id == orderId)
            ?? throw new KeyNotFoundException($"This book has no open order {orderId}.");

        if (!ReferenceEquals(order.Company, company))
        {
            throw new InvalidOperationException($"Order {orderId} belongs to '{order.Company.Name}', not to '{company.Name}'.");
        }

        _resting.Remove(order);
        Reject(order);

        return order;
    }

    private void Validate(OrderRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Unit);

        if (!ReferenceEquals(request.Unit.Company.Units.FirstOrDefault(unit => ReferenceEquals(unit, request.Unit)), request.Unit))
        {
            throw new ArgumentException($"Unit '{request.Unit.Name}' is not part of this simulation.", nameof(request));
        }

        if (request.Volume <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Volume, "An order volume must be greater than zero.");
        }

        Lots.RequireWholeTonnes(request.Volume, nameof(request));

        if (request.Kind == OrderKind.Limit && request.Price is null)
        {
            throw new ArgumentException("A limit order needs a price.", nameof(request));
        }

        if (request.Kind != OrderKind.Limit && request.Price is not null)
        {
            throw new ArgumentException($"A {request.Kind} order cannot carry a price.", nameof(request));
        }

        if (request.Kind == OrderKind.StopLoss && request.StopPrice is null)
        {
            throw new ArgumentException("A stop order needs a stop price.", nameof(request));
        }

        if (request.Kind != OrderKind.StopLoss && request.StopPrice is not null)
        {
            throw new ArgumentException($"A {request.Kind} order cannot carry a stop price.", nameof(request));
        }

        if (request.Price is { } price && (price < BandFloor || price > BandCeiling))
        {
            throw new ArgumentOutOfRangeException(
                nameof(request),
                price,
                $"A price of {price} is outside the volatility band {BandFloor} to {BandCeiling} around the last trade of {LastTradePrice}.");
        }
    }

    /// <summary>How much of an order the book could serve right now, without touching anything.</summary>
    private decimal Fillable(Order order) => Plan(order, order.Kind == OrderKind.Limit ? order.Price : null)
        .Sum(leg => leg.Volume);

    /// <summary>
    /// The one resting order that could serve this order in full, if the book holds one: a
    /// non-partial order matches a single counterparty, never two together (deck s16).
    /// </summary>
    private Order? FillWhole(Order incoming, decimal? limit)
    {
        foreach (Order resting in OppositeSide(incoming))
        {
            if (resting.Remaining < incoming.Remaining)
            {
                break;
            }

            decimal price = resting.Price!.Value;

            if (limit is { } ceiling && (incoming.Side == OrderSide.Buy ? price > ceiling : price < ceiling))
            {
                break;
            }

            if (!IsWithinBand(LastTradePrice, price, incoming.Price is null ? _simulation.Rules.MarketOrderBand : VolatilityBand))
            {
                break;
            }

            return resting;
        }

        return null;
    }

    /// <summary>
    /// Works out what an order would take from the book before anything is settled, walking the
    /// opposite side on price and then arrival and following the volatility band as each leg
    /// moves the last price. Nothing can change between planning and executing, so an all-or-
    /// nothing order can be killed on the strength of this plan.
    /// </summary>
    private List<(Order Resting, decimal Volume)> Plan(Order incoming, decimal? limit)
    {
        List<(Order Resting, decimal Volume)> legs = [];
        Order[] candidates = [.. OppositeSide(incoming)];
        decimal projectedLast = LastTradePrice;
        decimal remaining = incoming.Remaining;

        foreach (Order resting in candidates)
        {
            if (remaining <= 0m)
            {
                break;
            }

            if (resting.Remaining <= 0m)
            {
                continue;
            }

            // An all-or-none order is served whole or not at all, so an order that cannot take all
            // of it leaves it alone rather than part-filling it.
            if (resting.FillPolicy == FillPolicy.AllOrNone && resting.Remaining > remaining)
            {
                continue;
            }

            decimal price = resting.Price!.Value;

            if (limit is { } ceiling && (incoming.Side == OrderSide.Buy ? price > ceiling : price < ceiling))
            {
                break;
            }

            // An order without a price moves no further than the market-order limit; a priced one, the band.
            if (!IsWithinBand(projectedLast, price, incoming.Price is null ? _simulation.Rules.MarketOrderBand : VolatilityBand))
            {
                break;
            }

            decimal volume = Math.Min(remaining, resting.Remaining);
            legs.Add((resting, volume));
            remaining -= volume;
            projectedLast = price;
        }

        return legs;
    }

    private void Match(Order incoming, decimal? limit)
    {
        foreach ((Order resting, decimal volume) in Plan(incoming, limit))
        {
            Execute(incoming, resting, resting.Price!.Value, volume);
        }
    }

    /// <summary>
    /// The most an order without a price may pay a tonne: what it set aside at the top of the band
    /// when it was placed. The band follows each leg upwards, so without this cap a buy walking a
    /// thin book could reach offers above the money it promised.
    /// </summary>
    private static decimal? SpendCap(Order order) =>
        order.Side == OrderSide.Buy && order.Remaining > 0m ? order.EscrowedCash / order.Remaining : null;

    private IEnumerable<Order> OppositeSide(Order incoming) => incoming.Side == OrderSide.Buy
        ? _resting.Where(order => order.Side == OrderSide.Sell && order.Kind != OrderKind.StopLoss)
            .OrderBy(order => order.Price).ThenBy(order => order.Id)
        : _resting.Where(order => order.Side == OrderSide.Buy && order.Kind != OrderKind.StopLoss)
            .OrderByDescending(order => order.Price).ThenBy(order => order.Id);

    private void Execute(Order incoming, Order resting, decimal price, decimal volume)
    {
        Order buy = incoming.Side == OrderSide.Buy ? incoming : resting;
        Order sell = incoming.Side == OrderSide.Buy ? resting : incoming;
        decimal consideration = volume * price;

        _simulation.Ledger.SettleEscrow(sell.Company, buy.Company, Product, volume);
        _simulation.Cash.SettleEscrow(
            buy.Company,
            sell.Company,
            consideration,
            CashCategory.SecondaryPurchase,
            $"{Product} trade at {price}");

        buy.EscrowedCash -= consideration;
        buy.RecordFill(volume);
        sell.RecordFill(volume);

        _trades.Add(new Trade(_trades.Count + 1, Product, buy.Id, sell.Id, price, volume));
        LastTradePrice = price;
        _simulation.Journal.Record(TradeChannel.Exchange, Product, price, volume, buy.Company, sell.Company);

        if (resting.Remaining <= 0m)
        {
            _resting.Remove(resting);
            ReleaseUnusedCash(resting);
        }
    }

    /// <summary>Hands back whatever a finished or cancelled order set aside and did not spend.</summary>
    private void ReleaseUnusedCash(Order order)
    {
        if (order.EscrowedCash <= 0m)
        {
            return;
        }

        _simulation.Cash.ReleaseEscrow(order.Company, order.EscrowedCash);
        order.EscrowedCash = 0m;
    }

    private void CheckStops()
    {
        while (true)
        {
            Order? triggered = _resting.FirstOrDefault(order => order.Kind == OrderKind.StopLoss && IsTriggered(order));

            if (triggered is null)
            {
                return;
            }

            _resting.Remove(triggered);

            if (triggered.FillPolicy == FillPolicy.AllOrNone)
            {
                // Assumption: an all-or-none stop is killed when it triggers into a book that no
                // single counterparty can take whole, rather than waiting on as a limit order.
                if (FillWhole(triggered, SpendCap(triggered)) is { } whole)
                {
                    Execute(triggered, whole, whole.Price!.Value, triggered.Remaining);
                    ReleaseUnusedCash(triggered);
                }
                else
                {
                    Reject(triggered);
                }

                continue;
            }

            if (triggered.FillPolicy == FillPolicy.FillOrKill && Fillable(triggered) < triggered.Remaining)
            {
                Reject(triggered);
                continue;
            }

            Match(triggered, limit: SpendCap(triggered));
            CancelRemainder(triggered);
            ReleaseUnusedCash(triggered);
        }
    }

    private bool IsTriggered(Order stop)
    {
        return stop.Side == OrderSide.Sell
            ? LastTradePrice <= stop.StopPrice!.Value
            : LastTradePrice >= stop.StopPrice!.Value;
    }

    private void CancelRemainder(Order order)
    {
        if (order.Remaining > 0m)
        {
            Reject(order);
        }
    }

    /// <summary>Takes the rest of an order off the market and hands its escrow back.</summary>
    private void Reject(Order order)
    {
        if (order.Remaining > 0m && order.Side == OrderSide.Sell)
        {
            _simulation.Ledger.ReleaseEscrow(order.Company, Product, order.Remaining);
        }

        ReleaseUnusedCash(order);
        order.Status = OrderStatus.Cancelled;
    }

    private static bool IsWithinBand(decimal referencePrice, decimal price, decimal band) =>
        price >= referencePrice * (1m - band) && price <= referencePrice * (1m + band);

    public override string ToString() => $"{Product} book";
}
