using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// Intensity targets (recount B12): an optional per-sector benchmark in tCO2e per unit of
/// output. When set, a unit's free allocation is the benchmark times its annual output rather
/// than its share of the sector cake. Off by default, so the existing allocation is untouched.
/// </summary>
public sealed class IntensityTargetTests
{
    // Small enough that the share-based cake plus the benchmark entitlements still fit inside
    // the cap in every year, so the auction volume stays non-negative throughout the run.
    private const decimal Benchmark = 0.1m;

    private const decimal Output = 800_000m;

    [Fact]
    public void A_benchmark_unit_is_allocated_benchmark_times_output()
    {
        Simulation simulation = BenchmarkSimulation();

        simulation.Allocation.FreeAllocationFor(TestSimulation.Unit(simulation, 1), 1).Should().Be(80_000m);
        simulation.Allocation.FreeAllocationFor(TestSimulation.Unit(simulation, 1), 2).Should().Be(80_000m);
        simulation.Allocation.FreeAllocationFor(TestSimulation.Unit(simulation, 3), 1).Should().Be(80_000m);
    }

    [Fact]
    public void Sectors_without_a_benchmark_share_the_remaining_cake()
    {
        Simulation plain = TestSimulation.Build();
        Simulation benchmark = BenchmarkSimulation();

        // Power leaves the cake, so Cement (the only sector left in it) takes the whole
        // share-based cake rather than its emission-share slice of it.
        decimal plainCement = plain.Allocation.FreeAllocationFor(TestSimulation.Unit(plain, 4), 1);
        decimal benchmarkCement = benchmark.Allocation.FreeAllocationFor(TestSimulation.Unit(benchmark, 4), 1);
        benchmarkCement.Should().BeGreaterThan(plainCement);
        benchmarkCement.Should().Be(benchmark.Allocation.CapForYear(1) * 0.90m);
    }

    [Fact]
    public void Benchmark_allocations_leave_a_non_negative_auction_volume()
    {
        Simulation simulation = BenchmarkSimulation();

        foreach (int year in simulation.Allocation.Years)
        {
            simulation.Allocation.AuctionableVolumeForYear(year).Should().BeGreaterThanOrEqualTo(0m);
            simulation.Allocation.AuctionableVolumeForYear(year).Should().Be(
                simulation.Allocation.CapForYear(year) - simulation.Allocation.FreeAllocationForYear(year));
        }
    }

    [Fact]
    public void A_benchmark_without_an_output_is_refused()
    {
        Sector power = new("Power", 1m, TestSimulation.PowerMenu, intensityBenchmark: 0.5m);
        Company company = new(1, "Only Co", power, new Player(1, "Owner", PlayerKind.Human), 1_000_000m);
        company.AddUnit(new Unit(1, "Only Unit", company, 1_000_000m, [], 40_000_000m));
        Parameters parameters = TestSimulation.Parameters();
        TradingSystem system = new(1, "ETS", parameters, [power], [company]);

        Action build = () => Simulation.Create("Benchmark without output", 7UL, [system], [company.Owner]);

        build.Should().Throw<InvalidOperationException>().WithMessage("*AnnualOutput*");
    }

    [Fact]
    public void Benchmark_allocations_round_to_whole_tonnes()
    {
        Simulation simulation = TestSimulation.Build(
            powerIntensityBenchmark: 0.333333m,
            unitOutput: 1_000_000m);

        simulation.Allocation.FreeAllocationFor(TestSimulation.Unit(simulation, 1), 1).Should().Be(333_333m);
    }

    private static Simulation BenchmarkSimulation() =>
        TestSimulation.Build(powerIntensityBenchmark: Benchmark, unitOutput: Output);
}
