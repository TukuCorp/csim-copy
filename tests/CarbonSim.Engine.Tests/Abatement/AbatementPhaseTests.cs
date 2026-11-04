using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Abatement;

/// <summary>
/// A project's life as a timeline draws it: from the moment it was bought, through its build, to the
/// end of its lifetime, clipped to the run. The screen's bar and the status pill have to agree, so the
/// break-even reads the project's own status rather than working out a second one.
/// </summary>
public sealed class AbatementPhaseTests
{
    private static ImplementedAbatement Project(
        decimal upfront,
        decimal revenue,
        decimal buildYears = 1m,
        int lifetime = 10,
        int year = 1,
        decimal shareOfYear = 0m)
    {
        Unit unit = TestSimulation.Build().FindUnit(1);
        AbatementOption option = new("X1", "Test project", upfront, 1_000m, buildYears, lifetime, revenue);

        return ImplementedAbatement.Bought(unit, option, year, shareOfYear);
    }

    [Fact]
    public void A_project_that_pays_back_is_built_then_operates_then_runs_in_profit()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: 50m);

        project.PhasesThrough(lastYear: 3).Should().Equal(
            new AbatementPhase(AbatementStatus.Building, 1m, 2m),
            new AbatementPhase(AbatementStatus.Operating, 2m, 3m),
            new AbatementPhase(AbatementStatus.InProfit, 3m, 4m));
    }

    [Fact]
    public void Each_phase_agrees_with_the_status_the_project_reports_for_that_year()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: 50m);

        foreach (AbatementPhase phase in project.PhasesThrough(lastYear: 3))
        {
            project.StatusIn((int)phase.From).Should().Be(phase.Status);
        }
    }

    [Theory]
    [InlineData(1.30, AbatementStatus.Building)]
    [InlineData(1.49, AbatementStatus.Building)]
    [InlineData(1.50, AbatementStatus.Operating)]
    [InlineData(2.00, AbatementStatus.Operating)]
    [InlineData(3.99, AbatementStatus.Operating)]
    public void The_status_at_a_point_is_the_phase_the_bar_shows_there(decimal point, AbatementStatus expected)
    {
        // Bought a quarter into year 1 with a quarter-year build: the build ends inside year 1, where
        // the whole-year status already reads Operating.
        ImplementedAbatement project = Project(upfront: 1_000m, revenue: 50m, buildYears: 0.25m, shareOfYear: 0.25m);

        project.StatusIn(1).Should().Be(AbatementStatus.Operating, "the whole-year status is what the year's books use");
        project.StatusAt(point).Should().Be(expected);
        project.PhasesThrough(lastYear: 3).Single(phase => phase.From <= point && point < phase.To).Status.Should().Be(expected);
    }

    [Fact]
    public void The_status_at_a_point_reads_in_profit_and_expired_as_the_bar_does()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: 50m, lifetime: 2);

        project.StatusAt(2.5m).Should().Be(AbatementStatus.Operating);
        project.StatusAt(3.5m).Should().Be(AbatementStatus.InProfit);
        project.StatusAt(4m).Should().Be(AbatementStatus.Expired, "a two-year life that started at 2.0 ends at 4.0");
    }

    [Fact]
    public void A_project_bought_part_way_through_a_year_starts_its_bar_there()
    {
        ImplementedAbatement project = Project(upfront: 1_000m, revenue: 50m, buildYears: 0.75m, shareOfYear: 0.25m);

        project.PhasesThrough(lastYear: 3).Should().Equal(
            new AbatementPhase(AbatementStatus.Building, 1.25m, 2m),
            new AbatementPhase(AbatementStatus.Operating, 2m, 4m));
    }

    [Fact]
    public void A_project_that_costs_money_to_run_never_reaches_profit()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: -5m);

        project.PhasesThrough(lastYear: 3).Should().Equal(
            new AbatementPhase(AbatementStatus.Building, 1m, 2m),
            new AbatementPhase(AbatementStatus.Operating, 2m, 4m));
    }

    [Fact]
    public void A_project_that_needs_no_build_and_no_capital_is_in_profit_from_the_day_it_starts()
    {
        ImplementedAbatement project = Project(upfront: 0m, revenue: 50m, buildYears: 0m, shareOfYear: 0.5m);

        project.PhasesThrough(lastYear: 2).Should().Equal(
            new AbatementPhase(AbatementStatus.InProfit, 1.5m, 3m));
    }

    [Fact]
    public void A_project_whose_lifetime_ends_inside_the_run_stops_there()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: 10m, lifetime: 1);

        project.PhasesThrough(lastYear: 3).Should().Equal(
            new AbatementPhase(AbatementStatus.Building, 1m, 2m),
            new AbatementPhase(AbatementStatus.Operating, 2m, 3m));
    }

    [Fact]
    public void A_build_that_runs_past_the_end_of_the_run_is_cut_at_the_end()
    {
        ImplementedAbatement project = Project(upfront: 100m, revenue: 50m, buildYears: 5m, year: 2);

        project.PhasesThrough(lastYear: 3).Should().Equal(
            new AbatementPhase(AbatementStatus.Building, 2m, 4m));
    }
}
