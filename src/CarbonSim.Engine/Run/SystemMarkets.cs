using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;

namespace CarbonSim.Engine.Run;

/// <summary>
/// One trading system's markets, held together: the exchange's order books, the OTC desk and the
/// year's auctions all hang off the same scope, so a company's orders, offers and bids can only ever
/// meet its own system's instruments. A run with several systems keeps one of these per system.
/// </summary>
public sealed record SystemMarkets(
    ISystemScope Scope,
    Exchange Exchange,
    OtcMarket Otc,
    AuctionSchedule Auctions)
{
    public TradingSystem System => Scope.TradingSystem;

    public override string ToString() => System.Name;
}
