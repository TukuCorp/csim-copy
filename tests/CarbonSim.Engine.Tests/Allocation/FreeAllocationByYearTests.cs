using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// The free share may change from year to year (glossary, "Free Allowance Allocation % This Year"):
/// an exercise can phase free allocation out. With no schedule, every year takes the system's share,
/// exactly as before; a sector with a share of its own keeps it whatever the year's share is.
/// </summary>
public sealed class FreeAllocationByYearTests
{
    private static readonly decimal[] Schedule = [0.90m, 0.80m, 0.70m];

    [Fact]
    public void Each_year_hands_out_its_own_share_of_that_years_cap()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { FreeAllocationShareByYear = Schedule });

        for (int year = 1; year <= 3; year++)
        {
            decimal cap = simulation.Allocation.CapForYear(year);

            simulation.Allocation.FreeAllocationForYear(year).Should().Be(Math.Round(cap * Schedule[year - 1]));
            simulation.Allocation.AuctionableVolumeForYear(year).Should().Be(cap - Math.Round(cap * Schedule[year - 1]));
        }

        simulation.Units.Sum(unit => simulation.Allocation.FreeAllocationFor(unit, 3))
            .Should().Be(simulation.Allocation.FreeAllocationForYear(3), "the units share out the year's whole cake");
    }

    [Fact]
    public void Without_a_schedule_every_year_takes_the_system_share()
    {
        Simulation simulation = TestSimulation.Build();

        simulation.Rules.FreeAllocationShareByYear.Should().BeEmpty();

        for (int year = 1; year <= 3; year++)
        {
            simulation.Rules.FreeAllocationShareFor(year).Should().Be(0.90m);
            simulation.Allocation.FreeAllocationForYear(year).Should().Be(Math.Round(simulation.Allocation.CapForYear(year) * 0.90m));
        }
    }

    [Fact]
    public void A_sector_with_its_own_share_keeps_it_while_the_rest_follow_the_years_share()
    {
        Simulation simulation = TestSimulation.Build(
            cementFreeAllocationShare: 0.50m,
            rules: rules => rules with { FreeAllocationShareByYear = Schedule });
        decimal cap = simulation.Allocation.CapForYear(3);

        decimal power = simulation.Units.Where(unit => unit.Sector.Name == "Power").Sum(unit => simulation.Allocation.FreeAllocationFor(unit, 3));
        decimal cement = simulation.Units.Where(unit => unit.Sector.Name == "Cement").Sum(unit => simulation.Allocation.FreeAllocationFor(unit, 3));

        power.Should().Be(Math.Round(cap * TestSimulation.PowerShare * 0.70m));
        cement.Should().Be(Math.Round(cap * TestSimulation.CementShare * 0.50m));
    }

    [Fact]
    public void A_schedule_needs_one_share_between_0_and_1_for_every_year()
    {
        Parameters rules = TestSimulation.Parameters();

        (rules with { FreeAllocationShareByYear = [0.9m, 0.8m] }).Validate()
            .Should().Contain(error => error.Contains("freeAllocationShareByYear", StringComparison.Ordinal));
        (rules with { FreeAllocationShareByYear = [0.9m, 1.2m, 0.8m] }).Validate()
            .Should().Contain(error => error.Contains("freeAllocationShareByYear", StringComparison.Ordinal));
        (rules with { FreeAllocationShareByYear = Schedule }).Validate().Should().BeEmpty();
    }
}
