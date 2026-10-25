using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// How the cap comes down (audit B7; catalog `TargetEmissionsReductionsAtEndOfSimulation`): the
/// default path takes the same share off what is left each year; the linear path takes the same
/// share of the first year's cap off every year. A trainer may state the reduction as a target for
/// the last year, which is turned into the yearly rate the path needs to reach it.
/// </summary>
public sealed class CapPathTests
{
    [Fact]
    public void The_default_path_takes_the_same_share_off_what_is_left_each_year()
    {
        Simulation simulation = TestSimulation.Build();

        simulation.Rules.LinearCapReduction.Should().BeFalse();
        simulation.Allocation.CapForYear(3).Should().Be(Math.Round(TestSimulation.Cap * 0.97m * 0.97m));
    }

    [Fact]
    public void The_linear_path_takes_the_same_tonnes_off_every_year()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { LinearCapReduction = true, AnnualCapReductionRate = 0.10m });

        simulation.Allocation.CapForYear(1).Should().Be(TestSimulation.Cap);
        simulation.Allocation.CapForYear(2).Should().Be(TestSimulation.Cap * 0.90m);
        simulation.Allocation.CapForYear(3).Should().Be(TestSimulation.Cap * 0.80m);
    }

    [Fact]
    public void A_linear_path_may_not_fall_below_zero()
    {
        (TestSimulation.Parameters() with { LinearCapReduction = true, AnnualCapReductionRate = 0.60m }).Validate()
            .Should().Contain(error => error.Contains("annualCapReductionRate", StringComparison.Ordinal));
        (TestSimulation.Parameters() with { LinearCapReduction = true, AnnualCapReductionRate = 0.50m }).Validate()
            .Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_end_of_simulation_target_is_reached_in_the_last_year(bool linear)
    {
        decimal rate = Parameters.AnnualRateForTarget(0.19m, years: 3, linear);
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { LinearCapReduction = linear, AnnualCapReductionRate = rate });

        simulation.Allocation.CapForYear(3).Should().BeApproximately(TestSimulation.Cap * 0.81m, 1m);
        rate.Should().Be(linear ? 0.095m : 0.1m);
    }

    [Fact]
    public void A_one_year_simulation_has_no_yearly_rate_to_reach_a_target()
    {
        Parameters.AnnualRateForTarget(0.30m, years: 1, linear: false).Should().Be(0m);
    }
}
