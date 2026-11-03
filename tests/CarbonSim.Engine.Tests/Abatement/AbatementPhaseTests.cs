using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Abatement;

/// <summary>
/// A project's life as a timeline draws it: from the moment it was bought, through its build, to the
/// end of its lifetime, clipped to the run. The screen's bar and the status pill have to agree, so the
/// phases read the project's own status rather than working out a second break-even.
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
