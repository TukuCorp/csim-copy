using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// The exchange remembers every order it accepted, not only those still working: a player's trade
/// history is one row per order, however that order ended, with what it cost and who was on the
/// other side. Books are anchored on the floor (100) with a 10% band.
/// </summary>
public sealed class OrderHistoryTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);
    private static readonly Product Vintage2 = Product.Allowance(2);

    private static (Simulation Simulation, Exchange Exchange) Build()
    {
        Simulation simulation = TestSimulation.Build();
        Exchange exchange = new(simulation);
        TestSimulation.Running(simulation);

        foreach (Company company in simulation.Companies)
        {
            simulation.Ledger.Grant(company, Vintage1, 1_000_000m);
            simulation.Ledger.Grant(company, Vintage2, 1_000_000m);
        }

        return (simulation, exchange);
    }

    private static OrderRequest Limit(Simulation simulation, int unitId, OrderSide side, decimal volume, decimal price, Product? product = null, FillPolicy fillPolicy = FillPolicy.AllowPartial) =>
        new(simulation.FindUnit(unitId), product ?? Vintage1, side, OrderKind.Limit, volume, price, null, fillPolicy);

    [Fact]
    public void A_filled_order_stays_in_the_history_after_it_has_left_the_book()
    {
        (Simulation simulation, Exchange exchange) = Build();

        Order sell = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 105m));
        exchange.Place(Limit(simulation, 4, OrderSide.Buy, 100m, 105m));

        exchange.Book(Vintage1).OpenOrders.Should().BeEmpty("nothing is left working");

        OrderHistoryEntry entry = exchange.HistoryOf(sell.Company).Should().ContainSingle().Subject;
        entry.Order.Should().BeSameAs(sell);
        entry.Order.Status.Should().Be(OrderStatus.Filled);
        entry.Consideration.Should().Be(10_500m);
    }

    [Fact]
    public void A_cancelled_a_killed_and_a_resting_order_are_all_in_the_history_oldest_first_across_products()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Company company = simulation.FindUnit(1).Company;

        Order cancelled = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 105m));
        exchange.Cancel(company, cancelled.Id);
        Order killed = exchange.Place(Limit(simulation, 1, OrderSide.Buy, 100m, 95m, fillPolicy: FillPolicy.FillOrKill));
        Order resting = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 105m, Vintage2));

        exchange.HistoryOf(company).Select(entry => (entry.Order.Id, entry.Order.Status)).Should().Equal(
            (cancelled.Id, OrderStatus.Cancelled),
            (killed.Id, OrderStatus.Cancelled),
            (resting.Id, OrderStatus.Open));
        exchange.HistoryOf(company).Should().OnlyContain(entry => entry.Consideration == 0m && entry.Counterparties.Count == 0);
    }

    [Fact]
    public void An_order_filled_against_two_companies_adds_up_its_legs_and_names_them_both()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Unit first = simulation.FindUnit(4);
        Unit second = simulation.Units.First(unit => unit.Company != first.Company && unit.Company != simulation.FindUnit(1).Company);

        exchange.Place(Limit(simulation, first.Id, OrderSide.Sell, 40m, 101m));
        exchange.Place(Limit(simulation, second.Id, OrderSide.Sell, 60m, 102m));
        Order buy = exchange.Place(Limit(simulation, 1, OrderSide.Buy, 150m, 103m));

        OrderHistoryEntry entry = exchange.HistoryOf(buy.Company).Should().ContainSingle().Subject;

        entry.Order.FilledVolume.Should().Be(100m);
        entry.Order.Status.Should().Be(OrderStatus.PartiallyFilled);
        entry.Consideration.Should().Be((40m * 101m) + (60m * 102m));
        entry.Counterparties.Should().Equal(first.Company, second.Company);
    }

    [Fact]
    public void An_order_part_filled_and_then_cancelled_keeps_what_it_did()
    {
        (Simulation simulation, Exchange exchange) = Build();

        exchange.Place(Limit(simulation, 4, OrderSide.Sell, 40m, 101m));
        Order buy = exchange.Place(Limit(simulation, 1, OrderSide.Buy, 100m, 101m));
        exchange.Cancel(buy.Company, buy.Id);

        OrderHistoryEntry entry = exchange.HistoryOf(buy.Company).Should().ContainSingle().Subject;

        entry.Order.Status.Should().Be(OrderStatus.Cancelled);
        entry.Order.FilledVolume.Should().Be(40m);
        entry.Consideration.Should().Be(4_040m);
    }

    [Fact]
    public void An_order_remembers_the_year_it_was_placed_in()
    {
        (Simulation simulation, Exchange exchange) = Build();

        Order order = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 105m));

        order.Year.Should().Be(simulation.CurrentYear);
    }

    [Fact]
    public void A_company_sees_only_its_own_orders()
    {
        (Simulation simulation, Exchange exchange) = Build();

        exchange.Place(Limit(simulation, 4, OrderSide.Sell, 100m, 105m));

        exchange.HistoryOf(simulation.FindUnit(1).Company).Should().BeEmpty();
    }

    [Fact]
    public void An_order_the_company_cannot_back_never_reaches_its_history()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Company company = simulation.FindUnit(1).Company;

        Action sellMoreThanHeld = () => exchange.Place(Limit(simulation, 1, OrderSide.Sell, 2_000_000m, 105m));

        sellMoreThanHeld.Should().Throw<Exception>();
        exchange.HistoryOf(company).Should().BeEmpty();
    }

    [Fact]
    public void A_restored_book_keeps_closed_orders_and_a_resting_order_that_fills_later_shows_it()
    {
        (Simulation simulation, Exchange exchange) = Build();
        Company seller = simulation.FindUnit(1).Company;

        Order cancelled = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 105m));
        exchange.Cancel(seller, cancelled.Id);
        Order resting = exchange.Place(Limit(simulation, 1, OrderSide.Sell, 100m, 106m));

        ExchangeSnapshot snapshot = SimulationSnapshots.CaptureExchange(exchange);
        Exchange restored = new(simulation);
        restored.Restore(snapshot);

        restored.HistoryOf(seller).Select(entry => (entry.Order.Id, entry.Order.Status, entry.Order.Year)).Should().Equal(
            (cancelled.Id, OrderStatus.Cancelled, simulation.CurrentYear),
            (resting.Id, OrderStatus.Open, simulation.CurrentYear));

        restored.Place(Limit(simulation, 4, OrderSide.Buy, 100m, 106m));

        OrderHistoryEntry filled = restored.HistoryOf(seller).Last();
        filled.Order.Status.Should().Be(OrderStatus.Filled, "the history and the book hold the same order");
        filled.Consideration.Should().Be(10_600m);
    }
}
