using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The Controls page's end-of-year modifications for the years not yet granted (catalog
/// `EndOfYearModifications`) and the trainer's "Set Simulation Clock" (`SetSimulationClock`).
/// </summary>
public sealed class FutureYearsScreenTests : AdminScreenTestContext
{
    public FutureYearsScreenTests()
    {
        Snapshot = WithFutureYears(AdminViewFixture.Sample(SimulationId));
    }

    [Fact]
    public void The_years_not_yet_granted_are_listed_with_their_cap_and_free_share()
    {
        IRenderedComponent<AdminModifications> page = RenderPage<AdminModifications>();

        List<string> rows = [.. page.FindAll("#admin-future-years tbody tr").Select(row => row.TextContent)];

        rows.Should().HaveCount(2);
        rows[0].Should().Contain(Display.Tonnes(950_000m)).And.Contain(Display.Percent(0.9m));
    }

    [Fact]
    public void The_modification_sends_only_what_the_trainer_filled_in()
    {
        IRenderedComponent<AdminModifications> page = RenderPage<AdminModifications>();

        page.Find("#future-cap").Change("800000");
        page.Find("#future-rate").Change("5");
        page.Find("#future-free-share").Change("70");
        page.Find("#future-offset-factor").Change("50");
        page.Find("#future-growth-0-min").Change("1");
        page.Find("#future-growth-0-max").Change("3");
        page.Find("#admin-change-future-years").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("future:800000:0.05:0.7:0.5:Power 0.01..0.03");
    }

    [Fact]
    public void Growth_left_blank_is_not_sent()
    {
        IRenderedComponent<AdminModifications> page = RenderPage<AdminModifications>();

        page.Find("#future-free-share").Change("70");
        page.Find("#admin-change-future-years").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("future:::0.7::");
    }

    [Fact]
    public void A_stopped_clock_is_set_to_the_date_chosen()
    {
        Snapshot = WithFutureYears(AdminViewFixture.Sample(SimulationId, detailState: "Paused"));
        IRenderedComponent<AdminRun> page = Render();

        page.Find("#clock-month").Change("7");
        page.Find("#clock-day").Change("1");
        page.Find("#admin-set-clock").Click();

        // July 1 is half way through the twenty-minute year.
        Session.Actions.Should().ContainSingle().Which.Should().Be("clock:600");
    }

    [Fact]
    public void A_running_clock_offers_no_setting_and_says_why()
    {
        IRenderedComponent<AdminRun> page = Render();

        page.FindAll("#admin-set-clock").Should().BeEmpty();
        page.Find("#admin-clock-hint").TextContent.Should().Be(Strings["SetClockNeedsPause"].Value);
    }

    private static AdminSnapshot WithFutureYears(AdminSnapshot snapshot) => snapshot with
    {
        Run = snapshot.Run! with
        {
            FutureYears =
            [
                new AdminFutureYearView(2, 950_000m, 0.9m, 855_000m, 95_000m, 0m),
                new AdminFutureYearView(3, 921_500m, 0.9m, 829_350m, 92_150m, 0m),
            ],
        },
    };

    private IRenderedComponent<AdminRun> Render() => RenderComponent<AdminRun>(parameters => parameters
        .AddCascadingValue(Snapshot)
        .Add(component => component.SimulationId, SimulationId));

    private IRenderedComponent<TPage> RenderPage<TPage>()
        where TPage : AdminFunctionPage => RenderComponent<TPage>(parameters => parameters
        .AddCascadingValue(Snapshot)
        .Add(component => component.SimulationId, SimulationId));

    private IStringLocalizer<SharedStrings> Strings => Services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
