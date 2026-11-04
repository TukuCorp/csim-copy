using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// An order that does not accept partial fills (audit F3; overview [35:30]-[36:31]; catalog
/// `PartialFillsAccepted`): it trades only with one counterparty that can fill it whole in a single
/// trade, and until one comes it rests on the book. An order resting that way is never partly
/// filled by anyone else either. Books start anchored on 100 with a 10% band, as in ExchangeTests.
/// </summary>
public sealed class AllOrNoneOrderTests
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
        OrderKind kind = OrderKind.Limit,
        FillPolicy fillPolicy = FillPolicy.AllowPartial) =>
        new(simulation.FindUnit(unitId), Vintage1, side, kind, volume, price, null, fillPolicy);

    [Fact]
    public void It_rests_when_only_smaller_orders_could_fill_it_between_them()
    {
        (Simulation simulation, Exchange exchange) = Build();
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 104m));
        exchange.Place(Order(simulation, 2, OrderSide.Sell, 60m, 105m));

        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));

        buy.Status.Should().Be(OrderStatus.Open, "no single seller can fill 100 t whole, so it waits");
        buy.FilledVolume.Should().Be(0m);
        exchange.Book(Vintage1).Trades.Should().BeEmpty();
        exchange.Book(Vintage1).OpenOrders.Should().Contain(buy);
    }

    [Fact]
    public void It_trades_with_the_best_single_counterparty_that_can_fill_it_whole()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order small = exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 104m));
        exchange.Place(Order(simulation, 2, OrderSide.Sell, 150m, 106m));

        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));

        buy.Status.Should().Be(OrderStatus.Filled);
        exchange.Book(Vintage1).Trades.Should().ContainSingle()
            .Which.Should().Match<Trade>(trade => trade.Price == 106m && trade.Volume == 100m);
        small.Remaining.Should().Be(40m, "the cheaper offer could not fill the order whole, so it was passed over");
    }

    [Fact]
    public void A_resting_order_is_filled_whole_when_a_counterparty_big_enough_arrives()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));

        Order sell = exchange.Place(Order(simulation, 1, OrderSide.Sell, 150m, 105m));

        buy.Status.Should().Be(OrderStatus.Filled);
        exchange.Book(Vintage1).Trades.Should().ContainSingle()
            .Which.Should().Match<Trade>(trade => trade.Price == 110m && trade.Volume == 100m);
        sell.Remaining.Should().Be(50m, "the seller accepts partial fills, so its rest stays on the book");
        sell.Status.Should().Be(OrderStatus.PartiallyFilled);
    }

    [Fact]
    public void A_smaller_counterparty_passes_a_resting_order_by_and_trades_with_the_next_one()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order whole = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));
        Order next = exchange.Place(Order(simulation, 3, OrderSide.Buy, 50m, 105m));

        exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 100m));

        whole.FilledVolume.Should().Be(0m, "40 t cannot fill it whole");
        whole.Status.Should().Be(OrderStatus.Open);
        next.FilledVolume.Should().Be(40m);
        exchange.Book(Vintage1).Trades.Should().ContainSingle().Which.Price.Should().Be(105m);
    }

    [Fact]
    public void Two_such_orders_meet_only_at_the_same_size()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order sell = exchange.Place(Order(simulation, 1, OrderSide.Sell, 100m, 105m, fillPolicy: FillPolicy.AllOrNone));

        Order smaller = exchange.Place(Order(simulation, 4, OrderSide.Buy, 80m, 110m, fillPolicy: FillPolicy.AllOrNone));

        smaller.Status.Should().Be(OrderStatus.Open);
        sell.Status.Should().Be(OrderStatus.Open);

        Order same = exchange.Place(Order(simulation, 3, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));

        same.Status.Should().Be(OrderStatus.Filled);
        sell.Status.Should().Be(OrderStatus.Filled);
        smaller.Status.Should().Be(OrderStatus.Open);
    }

    [Fact]
    public void A_market_order_with_no_single_counterparty_is_cancelled_because_market_orders_do_not_rest()
    {
        (Simulation simulation, Exchange exchange) = Build();
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 104m));
        Company buyer = simulation.FindUnit(4).Company;
        decimal cashBefore = simulation.Cash.Available(buyer);

        Order buy = exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, kind: OrderKind.Market, fillPolicy: FillPolicy.AllOrNone));

        buy.Status.Should().Be(OrderStatus.Cancelled);
        buy.FilledVolume.Should().Be(0m);
        simulation.Cash.Available(buyer).Should().Be(cashBefore, "the money set aside comes back");
    }

    [Fact]
    public void A_triggered_stop_order_with_no_single_counterparty_is_cancelled_rather_than_partly_filled()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Order first = exchange.Place(Order(simulation, 1, OrderSide.Sell, 40m, 104m));
        Order second = exchange.Place(Order(simulation, 2, OrderSide.Sell, 60m, 105m));
        Order stop = exchange.Place(new OrderRequest(
            simulation.FindUnit(4), Vintage1, OrderSide.Buy, OrderKind.StopLoss, 100m, null, 102m, FillPolicy.AllOrNone));

        // A small trade at 103 lifts the last price over the stop.
        exchange.Place(Order(simulation, 1, OrderSide.Sell, 5m, 103m));
        exchange.Place(Order(simulation, 3, OrderSide.Buy, 5m, 103m));

        stop.Status.Should().Be(OrderStatus.Cancelled, "together the two sellers hold 100 t, but neither alone can fill it");
        stop.FilledVolume.Should().Be(0m);
        first.Remaining.Should().Be(40m);
        second.Remaining.Should().Be(60m);
    }

    [Fact]
    public void A_resting_order_restored_from_a_save_is_still_never_partly_filled()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Clock.Start();
        simulation.Ledger.Grant(simulation.FindCompany(1), Vintage1, 1_000_000m);
        simulation.Ledger.Grant(simulation.FindCompany(2), Vintage1, 1_000_000m);
        Order buy = run.Exchange.Place(Order(simulation, 4, OrderSide.Buy, 100m, 110m, fillPolicy: FillPolicy.AllOrNone));

        RestoredSimulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider());
        Simulation again = restored.Simulation;
        Order small = restored.Exchange.Place(Order(again, 1, OrderSide.Sell, 40m, 104m));
        Order resting = restored.Exchange.Book(Vintage1).OpenOrders.Single(order => order.Id == buy.Id);

        small.Status.Should().Be(OrderStatus.Open, "40 t cannot fill the restored order whole, so the seller waits too");
        resting.FilledVolume.Should().Be(0m);

        restored.Exchange.Place(Order(again, 2, OrderSide.Sell, 100m, 105m));

        resting.Status.Should().Be(OrderStatus.Filled);
        restored.Exchange.Book(Vintage1).Trades.Should().ContainSingle()
            .Which.Should().Match<Trade>(trade => trade.Price == 110m && trade.Volume == 100m);
    }
}
