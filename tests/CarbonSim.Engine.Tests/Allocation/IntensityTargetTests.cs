using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// An intensity target per sector (audit B12, console #32; catalog `CarbonIntensityTarget`,
/// `CarbonIntensityGrowth`): a sector that sets one is allocated by a benchmark, tonnes per unit of
/// normal operating profit, rather than by a share of the cap. Each of its units receives the
/// benchmark times what it earns in a normal year, and the benchmark moves by the sector's growth
/// each year. A sector without one is allocated exactly as before.
/// </summary>
public sealed class IntensityTargetTests
{
    private const decimal Target = 0.02m;

    [Fact]
    public void A_sector_with_a_target_gives_each_unit_the_benchmark_times_its_normal_profit()
    {
        Simulation simulation = TestSimulation.Build(cementIntensityTarget: Target);
        Unit kiln = TestSimulation.Unit(simulation, 4);

        // 4,000,000 t at 40 a tonne earns 160,000,000; at 0.02 t per unit of profit that is 3,200,000 t.
        simulation.Allocation.FreeAllocationFor(kiln, 1).Should().Be(3_200_000m);
        simulation.Allocation.FreeAllocationFor(kiln, 2).Should().Be(3_200_000m, "no growth keeps the benchmark where it was");
    }

    [Fact]
    public void The_benchmark_moves_by_the_sectors_growth_each_year()
    {
        Simulation simulation = TestSimulation.Build(cementIntensityTarget: Target, cementIntensityGrowth: -0.05m);
        Unit kiln = TestSimulation.Unit(simulation, 4);

        simulation.Allocation.FreeAllocationFor(kiln, 1).Should().Be(3_200_000m);
        simulation.Allocation.FreeAllocationFor(kiln, 2).Should().Be(3_040_000m);
        simulation.Allocation.FreeAllocationFor(kiln, 3).Should().Be(2_888_000m);
    }

    [Fact]
    public void The_other_sectors_keep_their_slice_of_the_cap_and_the_rest_of_the_cap_is_auctioned()
    {
        Simulation simulation = TestSimulation.Build(cementIntensityTarget: Target);
        Sector power = simulation.Sectors.Single(sector => sector.Name == "Power");
        decimal cap = simulation.Allocation.CapForYear(1);
        decimal powerFree = simulation.Units.Where(unit => unit.Sector == power).Sum(unit => simulation.Allocation.FreeAllocationFor(unit, 1));

        powerFree.Should().Be(Math.Round(cap * TestSimulation.PowerShare * 0.90m), "power keeps the system's share of its slice");
        simulation.Allocation.FreeAllocationForYear(1).Should().Be(powerFree + 3_200_000m);
        simulation.Allocation.AuctionableVolumeForYear(1).Should().Be(cap - powerFree - 3_200_000m);
    }

    [Fact]
    public void A_benchmark_that_hands_out_more_than_the_cap_leaves_nothing_to_auction_rather_than_a_negative_lot()
    {
        Simulation simulation = TestSimulation.Build(cementIntensityTarget: 0.1m);

        simulation.Allocation.FreeAllocationForYear(1).Should().BeGreaterThan(simulation.Allocation.CapForYear(1));
        simulation.Allocation.AuctionableVolumeForYear(1).Should().Be(0m);
    }

    [Fact]
    public void Without_a_target_nothing_moves()
    {
        Simulation plain = TestSimulation.Build();
        Simulation unset = TestSimulation.Build(cementIntensityGrowth: -0.05m);

        foreach (Unit unit in plain.Units)
        {
            unset.Allocation.FreeAllocationFor(unset.FindUnit(unit.Id), 1)
                .Should().Be(plain.Allocation.FreeAllocationFor(unit, 1), "a growth without a target allocates nothing by benchmark");
        }

        plain.Allocation.FreeAllocationForYear(1).Should().Be(Math.Round(plain.Allocation.CapForYear(1) * 0.90m));
    }

    [Fact]
    public void A_sector_refuses_a_negative_target_or_a_growth_of_minus_one_or_less()
    {
        Action negative = () => _ = new Sector("Cement", 0.4m, carbonIntensityTarget: -0.01m);
        Action collapse = () => _ = new Sector("Cement", 0.4m, carbonIntensityTarget: 0.02m, carbonIntensityGrowth: -1m);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        collapse.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_scenario_names_a_target_and_growth_a_save_keeps_them_and_a_bad_one_is_refused()
    {
        string json = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));
        Simulation simulation = ScenarioLoader.LoadJson(WithFirstSector(json, "\"carbonIntensityTarget\": 0.02, \"carbonIntensityGrowth\": -0.03, "), "intensity");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        Unit first = simulation.Units.First(unit => unit.Sector == simulation.Sectors[0]);

        simulation.Sectors[0].CarbonIntensityTarget.Should().Be(0.02m);
        simulation.Sectors[0].CarbonIntensityGrowth.Should().Be(-0.03m);
        simulation.Sectors.Skip(1).Should().OnlyContain(sector => sector.CarbonIntensityTarget == null && sector.CarbonIntensityGrowth == 0m);
        simulation.Allocation.FreeAllocationFor(first, 1).Should().Be(Math.Round(0.02m * first.NormalOperatingProfit, MidpointRounding.AwayFromZero));

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        restored.Sectors[0].CarbonIntensityTarget.Should().Be(0.02m);
        restored.Sectors[0].CarbonIntensityGrowth.Should().Be(-0.03m);

        Action negative = () => ScenarioLoader.LoadJson(WithFirstSector(json, "\"carbonIntensityTarget\": -1, "), "intensity-bad");
        Action collapse = () => ScenarioLoader.LoadJson(WithFirstSector(json, "\"carbonIntensityTarget\": 0.02, \"carbonIntensityGrowth\": -1, "), "intensity-growth-bad");

        negative.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("carbonIntensityTarget", StringComparison.Ordinal));
        collapse.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("carbonIntensityGrowth", StringComparison.Ordinal));
    }

    [Fact]
    public void A_change_to_the_years_not_yet_granted_keeps_the_benchmark()
    {
        Simulation simulation = TestSimulation.Build(cementIntensityTarget: Target);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        Unit kiln = TestSimulation.Unit(simulation, 4);

        run.ChangeFutureYears(new FutureYearChange { FreeAllocationShare = 0.5m });

        simulation.Allocation.FreeAllocationFor(kiln, 2).Should().Be(3_200_000m, "the benchmark, not the free share, allocates cement");
    }

    private static string WithFirstSector(string json, string fields)
    {
        int sectors = json.IndexOf("\"emissionShare\":", StringComparison.Ordinal);

        return json.Insert(sectors, fields);
    }
}
