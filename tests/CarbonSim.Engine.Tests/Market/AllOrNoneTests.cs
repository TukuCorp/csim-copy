using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// Without partial fills an order is filled whole by one counterparty or not at all (deck s16; catalog
/// `PartialFillsAccepted`). Immediate-or-cancel stays a separate choice: with it, an order that cannot
/// be filled whole now is killed; without it, the all-or-none order rests until somebody can fill it.
/// </summary>
public sealed class AllOrNoneTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    private static (Simulation Simulation, Exchange Exchange) Build()
    {
        Simulation simulation = TestSimulation.Build();
        Exchange exchange = new(simulation);
        TestSimulation.Running(simulation);
        simulation.Ledger.Grant(simulation.FindCompany(1), Vintage1, 1_000_000m);
        simulation.Ledger.Grant(simulation.FindCompany(2), Vintage1, 1_000_000m);

        return (simulation, exchange);
    }

    private static OrderRequest Order(
        Simulation simulation,
        int unitId,
        OrderSide side,
        decimal volume,
        decimal? price = null,
        FillPolicy fillPolicy = FillPolicy.AllowPartial) =>
        new(simulation.FindUnit(unitId), Vintage1, side, OrderKind.Limit, volume, price, null, fillPolicy);

    [Fact]
    public void An_all_or_none_order_that_the_book_cannot_cover_rests_instead_of_dying()
    {
        (Simulation simulation, Exchange exchange) = Build();
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 105m));

        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, FillPolicy.AllOrNone));

        buy.Status.Should().Be(OrderStatus.Open);
        buy.FilledVolume.Should().Be(0m);
        exchange.Book(Vintage1).Trades.Should().BeEmpty();
        exchange.Book(Vintage1).OpenOrders.Should().Contain(order => order.Id == buy.Id);
    }

    [Fact]
    public void A_counterparty_that_can_fill_it_whole_completes_the_resting_order()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, FillPolicy.AllOrNone));

        exchange.Place(Order(simulation, 1, OrderSide.Sell, 100m, 104m));

        buy.Status.Should().Be(OrderStatus.Filled);
        buy.FilledVolume.Should().Be(100m);
        exchange.Book(Vintage1).Trades.Should().ContainSingle().Which.Price.Should().Be(110m, "the resting bid sets the price");
        simulation.Cash.Escrowed(simulation.FindCompany(1)).Should().Be(0m);
    }

    [Fact]
    public void A_smaller_counterparty_cannot_part_fill_it()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, FillPolicy.AllOrNone));

        exchange.Place(Order(simulation, 1, OrderSide.Sell, 60m, 104m));

        buy.FilledVolume.Should().Be(0m);
        exchange.Book(Vintage1).Trades.Should().BeEmpty();
        exchange.Book(Vintage1).OpenOrders.Should().HaveCount(2, "both orders are still working");
    }

    [Fact]
    public void Two_counterparties_that_together_cover_it_still_do_not_fill_it()
    {
        (Simulation simulation, Exchange exchange) = Build();
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 50m, 105m));
        exchange.Place(Order(simulation, 2, OrderSide.Sell, 50m, 105m));

        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, FillPolicy.AllOrNone));

        buy.FilledVolume.Should().Be(0m);
        exchange.Book(Vintage1).Trades.Should().BeEmpty("a non-partial order matches one same-size counterparty, not two");
    }

    [Fact]
    public void Immediate_or_cancel_without_partial_fills_kills_the_order_instead_of_resting_it()
    {
        (Simulation simulation, Exchange exchange) = Build();
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 105m));

        Order kill = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, FillPolicy.FillOrKill));

        kill.Status.Should().Be(OrderStatus.Cancelled);
        exchange.Book(Vintage1).OpenOrders.Should().ContainSingle().Which.Side.Should().Be(OrderSide.Sell);
    }
}
