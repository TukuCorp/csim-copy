using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Run;

/// <summary>
/// The trainer's end-of-year modifications for years not yet granted (Spec p2, "changes in
/// allocations, emission growth rates, offset use; mid-game cap cuts"; catalog
/// `EndOfYearModifications`, `SectorModifications`, `OffsetSupplyAdjustments`): the cap, its yearly
/// reduction, the free share, a sector's growth band and the offset supply move for the years still to
/// come, the auctions of those years are laid out again from the new plan, and a year already granted
/// keeps what it was given.
/// </summary>
public sealed class FutureYearModificationTests
{
    [Fact]
    public void Before_year_1_a_new_cap_and_rate_relay_every_year_and_its_auctions()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        run.ChangeFutureYears(new FutureYearChange { Cap = 8_000_000m, AnnualCapReductionRate = 0.05m });

        simulation.Allocation.CapForYear(1).Should().Be(8_000_000m);
        simulation.Allocation.CapForYear(2).Should().Be(7_600_000m);
        simulation.Allocation.CapForYear(3).Should().Be(7_220_000m);
        simulation.Rules.AnnualCapReductionRate.Should().Be(0.05m);
        Conserved(simulation, run.Auctions);

        // The same plan built from scratch lays out the same auctions.
        Simulation fresh = TestSimulation.Build(
            forwardVintageShare: 0.20m,
            rules: rules => rules with { Cap = 8_000_000m, AnnualCapReductionRate = 0.05m });
        AuctionSchedule built = AuctionSchedule.Build(fresh);

        run.Auctions.Auctions.Select(auction => auction.Lots.ToArray())
            .Should().BeEquivalentTo(built.Auctions.Select(auction => auction.Lots.ToArray()), options => options.WithStrictOrdering());
    }

    [Fact]
    public void A_free_share_change_moves_only_the_years_not_yet_granted()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();
        decimal[] yearOne = [.. simulation.Units.Select(unit => simulation.Allocation.FreeAllocationFor(unit, 1))];
        decimal[] yearOneLots = [.. run.Auctions.Auctions.Where(auction => auction.Year == 1).SelectMany(auction => auction.Lots).Select(lot => lot.Volume)];

        run.ChangeFutureYears(new FutureYearChange { FreeAllocationShare = 0.70m });

        simulation.Units.Select(unit => simulation.Allocation.FreeAllocationFor(unit, 1)).Should().Equal(yearOne);
        run.Auctions.Auctions.Where(auction => auction.Year == 1).SelectMany(auction => auction.Lots).Select(lot => lot.Volume)
            .Should().Equal(yearOneLots, "year 1's auctions, and the forward lots in them, were already laid out and offered");

        for (int year = 2; year <= 3; year++)
        {
            decimal cap = simulation.Allocation.CapForYear(year);
            simulation.Allocation.FreeAllocationForYear(year).Should().Be(Math.Round(cap * 0.70m));
        }

        simulation.Rules.FreeAllocationShareFor(1).Should().Be(0.90m);
        simulation.Rules.FreeAllocationShareFor(3).Should().Be(0.70m);
        Conserved(simulation, run.Auctions);
        simulation.RulesRevision.Should().BePositive("the bots re-plan when the revision moves");
    }

    [Fact]
    public void A_sectors_new_growth_band_reshapes_its_units_later_years()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();
        Unit power = simulation.FindUnit(1);
        Unit cement = simulation.FindUnit(4);
        decimal powerYearOne = simulation.Allocation.BausEmissionsFor(power, 1);
        decimal[] cementPath = [.. Enumerable.Range(1, 3).Select(year => simulation.Allocation.BausEmissionsFor(cement, year))];

        run.ChangeFutureYears(new FutureYearChange { Growth = [new SectorBausGrowth("Power", 0.10m, 0.10m)] });

        simulation.Allocation.BausEmissionsFor(power, 1).Should().Be(powerYearOne);
        simulation.Allocation.BausEmissionsFor(power, 2).Should().BeApproximately(powerYearOne * 1.10m, 2m);
        simulation.Allocation.BausEmissionsFor(power, 3).Should().BeApproximately(powerYearOne * 1.21m, 3m);
        simulation.Allocation.BausGrowthFor(power).Should().Be(0.10m);
        Enumerable.Range(1, 3).Select(year => simulation.Allocation.BausEmissionsFor(cement, year)).Should().Equal(cementPath);
        simulation.Rules.BausGrowthBySector.Should().ContainSingle(growth => growth.Sector == "Power")
            .Which.MaxAnnualRate.Should().Be(0.10m);
    }

    [Fact]
    public void An_offset_supply_adjustment_scales_the_offsets_of_the_later_years()
    {
        Simulation simulation = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json"));
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();
        decimal yearOne = simulation.Allocation.OffsetSupplyForYear(1);
        decimal yearTwo = simulation.Allocation.OffsetSupplyForYear(2);

        run.ChangeFutureYears(new FutureYearChange { OffsetSupplyFactor = 0.5m });

        simulation.Allocation.OffsetSupplyForYear(1).Should().Be(yearOne);
        simulation.Allocation.OffsetSupplyForYear(2).Should().BeApproximately(yearTwo / 2m, simulation.Units.Count);
    }

    [Fact]
    public void A_change_the_government_can_no_longer_honour_is_refused_and_nothing_moves()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();
        decimal[] caps = [.. simulation.Allocation.Years.Select(simulation.Allocation.CapForYear)];

        // A fifth of year 2's auctionable volume is already in year 1's forward lots; a free share of
        // 100% would leave the government nothing to have sold it from.
        Action change = () => run.ChangeFutureYears(new FutureYearChange { FreeAllocationShare = 1m });

        change.Should().Throw<InvalidOperationException>();
        simulation.Allocation.Years.Select(simulation.Allocation.CapForYear).Should().Equal(caps);
        simulation.Rules.FreeAllocationShareByYear.Should().BeEmpty();
        Conserved(simulation, run.Auctions);
    }

    [Theory]
    [InlineData(0.0, null, null, null)]
    [InlineData(null, 1.0, null, null)]
    [InlineData(null, null, 1.5, null)]
    [InlineData(null, null, null, -0.5)]
    public void Out_of_range_values_are_refused(double? cap, double? rate, double? freeShare, double? offsetFactor)
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Action change = () => run.ChangeFutureYears(new FutureYearChange
        {
            Cap = (decimal?)cap,
            AnnualCapReductionRate = (decimal?)rate,
            FreeAllocationShare = (decimal?)freeShare,
            OffsetSupplyFactor = (decimal?)offsetFactor,
        });

        change.Should().Throw<ArgumentOutOfRangeException>();
        simulation.Allocation.CapForYear(1).Should().Be(TestSimulation.Cap);
    }

    [Fact]
    public void Once_the_last_year_is_granted_there_is_no_year_left_to_change()
    {
        Simulation simulation = TestSimulation.Build(years: 1);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();

        Action change = () => run.ChangeFutureYears(new FutureYearChange { Cap = 8_000_000m });

        change.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_save_keeps_the_modified_years()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Start();

        run.ChangeFutureYears(new FutureYearChange { Cap = 8_000_000m, AnnualCapReductionRate = 0.10m, FreeAllocationShare = 0.80m });
        RestoredSimulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider());

        restored.Simulation.Allocation.CapForYear(2).Should().Be(8_000_000m);
        restored.Simulation.Allocation.CapForYear(3).Should().Be(7_200_000m);
        restored.Simulation.Rules.AnnualCapReductionRate.Should().Be(0.10m);
        restored.Simulation.Rules.FreeAllocationShareFor(3).Should().Be(0.80m);
        Conserved(restored.Simulation, restored.Auctions);
    }

    /// <summary>
    /// Every vintage the plan gives the government is either still in its reserve or on offer in an
    /// auction that has not cleared; nothing is invented or lost by laying the auctions out again.
    /// </summary>
    private static void Conserved(Simulation simulation, AuctionSchedule auctions)
    {
        foreach (int vintage in simulation.Allocation.Years)
        {
            decimal onOffer = auctions.Auctions
                .Where(auction => !auction.IsCleared)
                .SelectMany(auction => auction.Lots)
                .Where(lot => lot.Vintage == vintage)
                .Sum(lot => lot.Volume);

            (simulation.Government.Held(vintage) + onOffer).Should().Be(
                simulation.Allocation.AuctionableVolumeForYear(vintage),
                $"vintage {vintage} is all in the reserve or on offer before any auction clears");
        }
    }
}
