using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Run;

/// <summary>
/// The console's Add Abatement and Edit Abatement during a run (catalog `AddNewSectorAbatement`,
/// `EditAbatement`): a sector's menu gains or changes a project for every unit of the sector from now
/// on, and a project a unit has already bought keeps the terms it was bought on.
/// </summary>
public sealed class AbatementDuringRunTests
{
    private static AbatementOption Option(Unit unit, string code) => unit.AbatementOptions.Single(option => option.Code == code);

    [Fact]
    public void A_new_project_reaches_every_unit_of_the_sector_sized_to_each_and_a_save_keeps_it()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();

        run.SetAbatementOption("Power", new AbatementMenu("P4", "Fuel switch", 0.10m, 80m, 0m, 1, 6));

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        foreach (Simulation loaded in new[] { simulation, restored })
        {
            loaded.FindSector("Power").AbatementMenu.Select(menu => menu.Code).Should().Equal("P1", "P2", "P3", "P4");

            foreach (int unitId in new[] { 1, 2, 3 })
            {
                AbatementOption p4 = Option(loaded.FindUnit(unitId), "P4");
                p4.AnnualReduction.Should().Be(200_000m, "a tenth of the 2 Mt baseline");
                p4.UpfrontCost.Should().Be(16_000_000m);
            }

            loaded.FindUnit(4).AbatementOptions.Should().NotContain(option => option.Code == "P4", "cement has its own menu");
        }
    }

    [Fact]
    public void An_edit_reprices_the_project_for_units_that_have_not_bought_it_and_a_bought_one_keeps_its_terms()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();
        Unit buyer = simulation.FindUnit(1);
        ImplementedAbatement bought = simulation.Abatements.Implement(buyer, Option(buyer, "P1"), 1);

        run.SetAbatementOption("Power", new AbatementMenu("P1", "Boiler and turbine efficiency", 0.08m, 150m, -2m, 1, 10));

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        foreach (Simulation loaded in new[] { simulation, restored })
        {
            loaded.FindSector("Power").AbatementMenu.Single(menu => menu.Code == "P1").AnnualReductionShare.Should().Be(0.08m);
            Option(loaded.FindUnit(2), "P1").AnnualReduction.Should().Be(160_000m, "unit 2 has not bought it, so it sees the new terms");
            Option(loaded.FindUnit(2), "P1").UpfrontCost.Should().Be(24_000_000m);

            Unit unit = loaded.FindUnit(1);
            Option(unit, "P1").AnnualReduction.Should().Be(100_000m, "unit 1 bought it on the old terms");
            loaded.Abatements.For(unit).Should().ContainSingle().Which.ReductionIn(2).Should().Be(100_000m);
            loaded.Abatements.CanImplement(unit, Option(unit, "P1"), 1).Should().BeFalse();
        }

        bought.Option.AnnualReduction.Should().Be(100_000m);
    }

    [Fact]
    public void A_sector_that_does_not_exist_changes_nothing()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Action missing = () => run.SetAbatementOption("Steel", new AbatementMenu("S1", "Arc furnace", 0.1m, 50m, 0m, 1, 5));

        missing.Should().Throw<KeyNotFoundException>();
        simulation.FindSector("Power").AbatementMenu.Should().HaveCount(3);
        simulation.FindUnit(1).AbatementOptions.Should().HaveCount(3);
    }
}
