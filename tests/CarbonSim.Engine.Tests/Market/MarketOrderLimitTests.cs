using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// Market orders have a variation limit of their own (catalog `MarketOrderVariationLimitPercent`):
/// how far from the last trade an order without a price may be filled. Left unset it is the
/// volatility band, so a market order reaches everything a limit order could; set tighter, a market
/// order stops short while a limit order still trades across the whole band. Both sides are pinned.
/// </summary>
public sealed class MarketOrderLimitTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    private static (Simulation Simulation, OrderBook Book) Book(decimal? limit)
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { MarketOrderVariationLimit = limit });
        OrderBook book = SimulationRun.Create(simulation, new TestTimeProvider()).Exchange.Book(Vintage1);
        book.Reanchor(100m);
        simulation.Ledger.Grant(simulation.FindCompany(1), Vintage1, 1_000m);
        simulation.Ledger.Grant(simulation.FindCompany(2), Vintage1, 1_000m);

        return (simulation, book);
    }

    [Fact]
    public void Without_a_limit_of_its_own_a_market_buy_reaches_an_offer_anywhere_in_the_band()
    {
        (Simulation simulation, OrderBook book) = Book(limit: null);
        book.Submit(new OrderRequest(simulation.FindUnit(4), Vintage1, OrderSide.Sell, OrderKind.Limit, 100m, 108m));

        Order buy = book.Submit(new OrderRequest(simulation.FindUnit(1), Vintage1, OrderSide.Buy, OrderKind.Market, 100m));

        buy.FilledVolume.Should().Be(100m);
        book.LastTradePrice.Should().Be(108m);
    }

    [Fact]
    public void A_tighter_limit_stops_a_market_buy_short_while_a_limit_buy_still_trades()
    {
        (Simulation simulation, OrderBook book) = Book(limit: 0.05m);
        Company buyer = simulation.FindCompany(1);
        decimal capital = buyer.Capital;
        book.Submit(new OrderRequest(simulation.FindUnit(4), Vintage1, OrderSide.Sell, OrderKind.Limit, 100m, 108m));

        Order market = book.Submit(new OrderRequest(simulation.FindUnit(1), Vintage1, OrderSide.Buy, OrderKind.Market, 100m));

        market.FilledVolume.Should().Be(0m, "108 is 8% above the last trade and market orders may move 5%");
        market.Status.Should().Be(OrderStatus.Cancelled);
        simulation.Cash.Escrowed(buyer).Should().Be(0m, "the money set aside comes back");
        buyer.Capital.Should().Be(capital);

        Order limit = book.Submit(new OrderRequest(simulation.FindUnit(1), Vintage1, OrderSide.Buy, OrderKind.Limit, 100m, 108m));

        limit.FilledVolume.Should().Be(100m, "the 10% band still governs a priced order");
    }

    [Fact]
    public void Without_a_limit_of_its_own_a_market_sell_reaches_a_bid_anywhere_in_the_band()
    {
        (Simulation simulation, OrderBook book) = Book(limit: null);
        book.Submit(new OrderRequest(simulation.FindUnit(1), Vintage1, OrderSide.Buy, OrderKind.Limit, 100m, 93m));

        Order sell = book.Submit(new OrderRequest(simulation.FindUnit(4), Vintage1, OrderSide.Sell, OrderKind.Market, 100m));

        sell.FilledVolume.Should().Be(100m);
    }

    [Fact]
    public void A_tighter_limit_stops_a_market_sell_short_and_hands_the_allowances_back()
    {
        (Simulation simulation, OrderBook book) = Book(limit: 0.05m);
        Company seller = simulation.FindCompany(2);
        book.Submit(new OrderRequest(simulation.FindUnit(1), Vintage1, OrderSide.Buy, OrderKind.Limit, 100m, 93m));

        Order sell = book.Submit(new OrderRequest(simulation.FindUnit(4), Vintage1, OrderSide.Sell, OrderKind.Market, 100m));

        sell.FilledVolume.Should().Be(0m, "93 is 7% below the last trade");
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m);
        simulation.Ledger.Available(seller, Vintage1).Should().Be(1_000m);
    }

    [Fact]
    public void A_limit_must_be_a_share_above_zero_and_at_most_one()
    {
        Parameters rules = TestSimulation.Parameters();

        (rules with { MarketOrderVariationLimit = 0m }).Validate().Should().Contain(error => error.Contains("marketOrderVariationLimit", StringComparison.Ordinal));
        (rules with { MarketOrderVariationLimit = 1.5m }).Validate().Should().Contain(error => error.Contains("marketOrderVariationLimit", StringComparison.Ordinal));
        (rules with { MarketOrderVariationLimit = 0.05m }).Validate().Should().BeEmpty();
        rules.MarketOrderBand.Should().Be(rules.VolatilityBand, "an unset limit is the band");
    }
}
