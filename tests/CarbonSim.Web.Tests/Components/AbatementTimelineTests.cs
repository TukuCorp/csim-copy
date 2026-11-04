using AngleSharp.Dom;
using Bunit;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The dashboard and the Abatement page draw one timeline: a row per project, a bar across the run's
/// years in its phases, the years above it, today marked on it and a legend under it. The fixture's run
/// is three years long and sits 45% of the way through year 1.
/// </summary>
public sealed class AbatementTimelineTests : ScreenTestContext
{
    public AbatementTimelineTests()
    {
        PlayerView sample = PlayerViewFixture.Sample(SimulationId);

        View = sample with
        {
            Abatements =
            [
                sample.Abatements[0] with
                {
                    Phases =
                    [
                        new AbatementPhaseView("Building", 1m, 2m),
                        new AbatementPhaseView("Operating", 2m, 3.5m),
                        new AbatementPhaseView("InProfit", 3.5m, 4m),
                    ],
                },
            ],
        };
    }

    [Fact]
    public void The_dashboard_draws_each_project_in_its_phases_across_the_run()
    {
        IRenderedComponent<Dashboard> page = RenderDashboard();

        AssertBar(page.Find(".abatement-timeline"));
    }

    [Fact]
    public void The_abatement_page_draws_the_same_timeline_under_abatement_undertaken()
    {
        IRenderedComponent<Abatement> page = RenderComponent<Abatement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#abatement-undertaken .abatement-timeline").Should().NotBeNull();
        AssertBar(page.Find("#abatement-undertaken .abatement-timeline"));
        page.Find("#abatement-undertaken").TextContent.Should().Contain("1,606,662", "the undertaken list still says what the project cost");
    }

    [Fact]
    public void The_timeline_has_the_run_s_years_a_legend_and_a_marker_at_today()
    {
        IElement timeline = RenderDashboard().Find(".abatement-timeline");

        timeline.QuerySelectorAll(".timeline-year").Select(year => year.TextContent.Trim())
            .Should().Equal(
                Localizer(Services)["Year_X", 1].Value,
                Localizer(Services)["Year_X", 2].Value,
                Localizer(Services)["Year_X", 3].Value);

        // 45% of the way through the first of three years: 9 of 20 minutes gone (11 left).
        timeline.QuerySelector(".timeline-now")!.GetAttribute("style").Should().Contain("left: 15.00%");

        timeline.QuerySelector(".timeline-legend")!.TextContent.Should()
            .Contain(Localizer(Services)["Building"].Value)
            .And.Contain(Localizer(Services)["Operating"].Value)
            .And.Contain(Localizer(Services)["InProfit"].Value);
    }

    [Fact]
    public void The_bar_can_be_read_without_seeing_the_colours()
    {
        IElement bar = RenderDashboard().Find(".abatement-timeline .timeline-bar");

        bar.GetAttribute("role").Should().Be("img");
        bar.GetAttribute("aria-label").Should().Contain(Localizer(Services)["Operating"].Value);
    }

    [Fact]
    public void The_bar_s_geometry_does_not_depend_on_the_reader_s_decimal_comma()
    {
        using CultureScope vietnamese = new("vi-VN");

        IElement building = RenderDashboard().Find(".timeline-phase-building");

        building.GetAttribute("style").Should().Contain("width: 33.33%", "a comma in a style would lose the bar's size");
    }

    [Fact]
    public void A_company_with_no_projects_sees_the_empty_note_rather_than_an_empty_chart()
    {
        View = View with { Abatements = [] };

        IRenderedComponent<Dashboard> page = RenderDashboard();

        page.FindAll(".abatement-timeline").Should().BeEmpty();
    }

    [Fact]
    public void The_comparison_sets_the_company_s_cost_beside_the_average_of_the_board()
    {
        // The board's two rows average (2.50 + 4.00) / 2; the company stands below that.
        IElement comparison = RenderDashboard().Find("#compliance-comparison");

        comparison.QuerySelector("#comparison-mine")!.TextContent.Should().Contain("+2.50");
        comparison.QuerySelector("#comparison-average")!.TextContent.Should().Contain("+3.25");
        Charts.Options.Should().Contain(option => option.Contains("\"bar\"") && option.Contains("3.25") && option.Contains("2.5"));
    }

    [Fact]
    public void The_comparison_labels_say_the_company_s_cost_per_tonne_and_the_leaderboard_average()
    {
        // Both sides are the board's own figure, overall cost per tonne: the company's, and the plain
        // average of every row on the leaderboard the player was given.
        IElement comparison = RenderDashboard().Find("#compliance-comparison");
        string[] labels = [.. comparison.QuerySelectorAll("dt").Select(term => term.TextContent.Trim())];

        labels.Should().Equal("Your company's cost per tonne to date", "Leaderboard average cost per tonne");
        Charts.Options.Should().Contain(option => option.Contains("Leaderboard average cost per tonne"));
    }

    [Fact]
    public void The_comparison_holds_when_the_company_is_above_the_average_and_when_its_cost_is_negative()
    {
        View = View with
        {
            Compliance = View.Compliance with { OverallMarginalCost = 9m },
            Leaderboard = [View.Leaderboard[0] with { MarginalCostOfCompliance = 9m }, View.Leaderboard[1] with { MarginalCostOfCompliance = -3m }],
        };
        IElement above = RenderDashboard().Find("#compliance-comparison");

        above.QuerySelector("#comparison-mine")!.TextContent.Should().Contain("+9.00");
        above.QuerySelector("#comparison-average")!.TextContent.Should().Contain("+3.00");

        View = View with
        {
            Compliance = View.Compliance with { OverallMarginalCost = -5m },
            Leaderboard = [View.Leaderboard[0] with { MarginalCostOfCompliance = -5m }, View.Leaderboard[1] with { MarginalCostOfCompliance = 1m }],
        };
        IElement below = RenderDashboard().Find("#compliance-comparison");

        below.QuerySelector("#comparison-mine")!.TextContent.Should().Contain("-5.00");
        below.QuerySelector("#comparison-average")!.TextContent.Should().Contain("-2.00");
    }

    [Fact]
    public void The_comparison_keeps_the_board_private_when_the_trainer_has_hidden_it()
    {
        // A hidden board reaches the screen empty; an average of it would give the board away anyway.
        View = View with { Leaderboard = [] };

        RenderDashboard().FindAll("#compliance-comparison").Should().BeEmpty();
    }

    private static void AssertBar(IElement timeline)
    {
        timeline.QuerySelectorAll(".timeline-row").Should().ContainSingle();
        timeline.QuerySelector(".timeline-row")!.TextContent.Should().Contain("Boiler efficiency").And.Contain("Delta Unit 1");

        // Year 1 to the end of year 3 is three years: a whole year is a third of the bar.
        Style(timeline, ".timeline-phase-building").Should().Contain("left: 0.00%").And.Contain("width: 33.33%");
        Style(timeline, ".timeline-phase-operating").Should().Contain("left: 33.33%").And.Contain("width: 50.00%");
        Style(timeline, ".timeline-phase-inprofit").Should().Contain("left: 83.33%").And.Contain("width: 16.67%");
    }

    private static string Style(IElement timeline, string selector) =>
        timeline.QuerySelector(selector)!.GetAttribute("style")!;

    private IRenderedComponent<Dashboard> RenderDashboard() =>
        RenderComponent<Dashboard>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));
}
