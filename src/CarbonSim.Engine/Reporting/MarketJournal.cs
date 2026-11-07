using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Reporting;

/// <summary>Which market a trade happened on.</summary>
public enum TradeChannel
{
    Auction,
    Exchange,
    Otc,
}

/// <summary>One completed trade: who bought, who sold, at what price, for how much.</summary>
public sealed record MarketTrade(
    long Sequence,
    int Year,
    TradeChannel Channel,
    Product Product,
    decimal Price,
    decimal Volume,
    Company Buyer,
    Company? Seller,
    TimeSpan AtYearOffset = default)
{
    /// <summary>Money that changed hands.</summary>
    public decimal Consideration => Price * Volume;

    public override string ToString() =>
        $"Year {Year} {Channel} {Volume} {Product} at {Price} ({Buyer.Name} from {Seller?.Name ?? "the government"})";
}

/// <summary>
/// Every trade the simulation has seen, in the order it happened. The system report and the
/// price averages are built from this rather than from the markets themselves, so a cleared
/// auction keeps showing up after its bids are gone.
/// </summary>
public sealed class MarketJournal
{
    private readonly ISystemScope _simulation;
    private readonly List<MarketTrade> _trades = [];

    internal MarketJournal(ISystemScope simulation)
    {
        _simulation = simulation;
    }

    public IReadOnlyList<MarketTrade> Trades => _trades;

    /// <summary>
    /// Puts back every trade in the order and with the sequence numbers it was recorded under,
    /// so the reports, the price averages and later trades all read as one history. A trade's
    /// channel and price are stored rather than re-derived: a cleared auction is gone from the
    /// market long before the report is read.
    /// </summary>
    internal void Restore(MarketJournalSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _trades.Clear();

        foreach (MarketTradeSnapshot trade in snapshot.Trades)
        {
            _trades.Add(new MarketTrade(
                trade.Sequence,
                trade.Year,
                trade.Channel,
                trade.Product.ToProduct(),
                trade.Price,
                trade.Volume,
                _simulation.FindCompany(trade.BuyerCompanyId),
                trade.SellerCompanyId is { } sellerId ? _simulation.FindCompany(sellerId) : null,
                trade.AtYearOffset));
        }
    }

    /// <summary>Trades between two years inclusive, optionally one channel and one instrument kind.</summary>
    public IEnumerable<MarketTrade> Between(int fromYear, int toYear, TradeChannel? channel = null, ProductKind? kind = null)
    {
        return _trades
            .Where(trade => trade.Year >= fromYear && trade.Year <= toYear)
            .Where(trade => channel is null || trade.Channel == channel)
            .Where(trade => kind is null || trade.Product.Kind == kind);
    }

    /// <summary>Trades of one year.</summary>
    public IEnumerable<MarketTrade> In(int year, TradeChannel? channel = null, ProductKind? kind = null) =>
        Between(year, year, channel, kind);

    /// <summary>Volume traded between two years.</summary>
    public decimal Volume(int fromYear, int toYear, TradeChannel? channel = null, ProductKind? kind = null) =>
        Between(fromYear, toYear, channel, kind).Sum(trade => trade.Volume);

    /// <summary>Money paid between two years.</summary>
    public decimal Consideration(int fromYear, int toYear, TradeChannel? channel = null, ProductKind? kind = null) =>
        Between(fromYear, toYear, channel, kind).Sum(trade => trade.Consideration);

    /// <summary>Average price between two years, weighted by the volume actually traded.</summary>
    public decimal AveragePrice(int fromYear, int toYear, TradeChannel? channel = null, ProductKind? kind = null)
    {
        decimal volume = Volume(fromYear, toYear, channel, kind);

        return volume <= 0m ? 0m : Consideration(fromYear, toYear, channel, kind) / volume;
    }

    internal void Record(TradeChannel channel, Product product, decimal price, decimal volume, Company buyer, Company? seller)
    {
        _trades.Add(new MarketTrade(_trades.Count + 1, _simulation.CurrentYear, channel, product, price, volume, buyer, seller, _simulation.YearOffset));
    }
}
