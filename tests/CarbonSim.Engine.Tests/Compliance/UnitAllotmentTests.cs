using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Compliance;

/// <summary>
/// I6, transfers between a company's units: the engine keeps instruments at company level, so the
/// unit's own share is an allotment of what the company holds. The free allocation is allotted to
/// the unit it is due on, a transfer re-splits the allotments between two units of one company, and
/// the year end draws the surrendered tonnage out of the units that hold it. None of it moves the
/// company's balances, so the year-end figures - and the golden - stay where they were.
/// </summary>
public sealed class UnitAllotmentTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    /// <summary>A run under way, with year 1's free allocation already handed out. Units 1 and 2
    /// belong to one company; unit 3 belongs to another.</summary>
    private static (SimulationRun Run, Simulation Simulation) Started()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        run.Start();

        return (run, simulation);
    }

    [Fact]
    public void The_free_allocation_is_allotted_to_the_unit_it_is_due_on()
    {
        (_, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);
        Company company = TestSimulation.Company(simulation, 1);

        simulation.Allotments.Allotted(first, Vintage1).Should().Be(
            simulation.Allocation.FreeAllocationFor(first, 1));
        simulation.Allotments.Allotted(second, Vintage1).Should().Be(
            simulation.Allocation.FreeAllocationFor(second, 1));
        simulation.Allotments.Allotted(company, Vintage1).Should().Be(
            simulation.Ledger.Available(company, Vintage1),
            "with nothing carried in, every allowance the year handed the company is allotted to a unit");
    }

    [Fact]
    public void The_offset_supply_is_allotted_to_the_unit_it_is_due_on()
    {
        (_, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Company company = TestSimulation.Company(simulation, 1);

        simulation.Allotments.Allotted(first, Product.Offset).Should().Be(
            simulation.Allocation.OffsetSupplyFor(first, 1));
        simulation.Allotments.Allotted(company, Product.Offset).Should().Be(
            simulation.Ledger.Available(company, Product.Offset));
    }

    [Fact]
    public void A_transfer_moves_an_allotment_between_two_units_of_one_company()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);
        Company company = TestSimulation.Company(simulation, 1);
        decimal before = simulation.Ledger.Available(company, Vintage1);
        decimal from = simulation.Allotments.Allotted(first, Vintage1);
        decimal to = simulation.Allotments.Allotted(second, Vintage1);

        run.TransferBetweenUnits(first, second, Vintage1, 10_000m);

        simulation.Allotments.Allotted(first, Vintage1).Should().Be(from - 10_000m);
        simulation.Allotments.Allotted(second, Vintage1).Should().Be(to + 10_000m);
        simulation.Allotments.Allotted(company, Vintage1).Should().Be(from + to, "the company still holds exactly what it did");
        simulation.Ledger.Available(company, Vintage1).Should().Be(before, "a transfer moves nothing out of the company");
    }

    [Fact]
    public void A_transfer_between_units_of_two_companies_is_refused()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit mine = TestSimulation.Unit(simulation, 1);
        Unit theirs = TestSimulation.Unit(simulation, 3);
        decimal before = simulation.Allotments.Allotted(mine, Vintage1);

        Action transfer = () => run.TransferBetweenUnits(mine, theirs, Vintage1, 1_000m);

        transfer.Should().Throw<InvalidOperationException>().WithMessage("*one company's own units*");
        simulation.Allotments.Allotted(mine, Vintage1).Should().Be(before, "a refused transfer moves nothing");
    }

    [Fact]
    public void A_transfer_of_more_than_the_unit_holds_is_refused()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);
        decimal held = simulation.Allotments.Allotted(first, Vintage1);

        Action transfer = () => run.TransferBetweenUnits(first, second, Vintage1, held + 1m);

        transfer.Should().Throw<InvalidOperationException>().WithMessage("*holds only*");
    }

    [Fact]
    public void A_transfer_of_a_fraction_of_a_tonne_or_of_nothing_is_refused()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);

        Action fraction = () => run.TransferBetweenUnits(first, second, Vintage1, 1.5m);
        Action none = () => run.TransferBetweenUnits(first, second, Vintage1, 0m);

        fraction.Should().Throw<ArgumentOutOfRangeException>();
        none.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_transfer_after_the_year_is_settled_is_refused()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);
        Company company = TestSimulation.Company(simulation, 1);

        simulation.Compliance.Reconcile(company, 1);

        Action transfer = () => run.TransferBetweenUnits(first, second, Vintage1, 1_000m);

        transfer.Should().Throw<InvalidOperationException>().WithMessage("*settled*");
    }

    [Fact]
    public void The_year_end_draws_what_it_surrenders_out_of_the_units_that_hold_it()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);
        Company company = TestSimulation.Company(simulation, 1);
        decimal allFirst = simulation.Allotments.Allotted(first, Vintage1);

        // Both units hold their free share and the company is short, so the year end surrenders
        // everything it has: the units are left holding nothing, and never more than the company does.
        simulation.Compliance.Reconcile(company, 1);

        simulation.Compliance.For(company, 1)!.AllowancesSurrendered.Should().BeGreaterThan(0m);
        simulation.Allotments.Allotted(first, Vintage1).Should().BeLessThan(allFirst);
        simulation.Allotments.Allotted(company, Vintage1).Should().BeLessThanOrEqualTo(
            simulation.Ledger.Available(company, Vintage1));
        simulation.Allotments.Allotted(second, Vintage1).Should().Be(0m, "the year took everything both units held");
    }

    [Fact]
    public void An_allotment_survives_a_save_and_a_reload()
    {
        (SimulationRun run, Simulation simulation) = Started();
        Unit first = TestSimulation.Unit(simulation, 1);
        Unit second = TestSimulation.Unit(simulation, 2);

        run.TransferBetweenUnits(first, second, Vintage1, 500m);

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);
        RestoredSimulation restored = SimulationSnapshots.Restore(saved, new TestTimeProvider());

        Unit replayedFirst = restored.Simulation.FindUnit(first.Id);
        Unit replayedSecond = restored.Simulation.FindUnit(second.Id);

        restored.Simulation.Allotments.Allotted(replayedFirst, Vintage1).Should().Be(
            simulation.Allotments.Allotted(first, Vintage1));
        restored.Simulation.Allotments.Allotted(replayedSecond, Vintage1).Should().Be(
            simulation.Allotments.Allotted(second, Vintage1));
        restored.Simulation.Allotments.Allotted(replayedSecond, Vintage1).Should().BeGreaterThan(
            restored.Simulation.Allocation.FreeAllocationFor(replayedSecond, 1),
            "the reloaded run keeps the tonnage the transfer moved onto the second unit");
    }

}
