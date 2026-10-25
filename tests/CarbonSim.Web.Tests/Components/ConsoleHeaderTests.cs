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
/// The original console carries the run's date, the time left, its state and a way to the
/// messages in the header of every page, so a trainer on the reports still sees the clock.
/// </summary>
public sealed class ConsoleHeaderTests : AdminScreenTestContext
{
    [Fact]
    public void Every_console_page_carries_the_date_the_time_left_the_state_and_the_messages()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        AdminRunDetail run = Snapshot.Run!;

        IRenderedComponent<AdminLayout> layout = RenderComponent<AdminLayout>(parameters =>
            parameters.Add(component => component.Body, builder => { }));

        string header = layout.Find("#console-clock").TextContent;

        header.Should().Contain(Display.VirtualDate(run.Parameters.YearLength - run.TimeLeftInYear, run.Parameters.YearLength));
        header.Should().Contain(Display.Duration(run.TimeLeftInYear));
        layout.Find("#console-clock .pill").TextContent.Trim().Should().Be(Display.State(Strings, run.State));
        layout.Find("#console-messages").GetAttribute("href").Should().Be(AdminRoute.Run(SimulationId) + "#admin-announcement");
    }

    [Fact]
    public void A_year_with_no_time_to_count_shows_the_state_alone()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId, detailState: "YearEnded");

        IRenderedComponent<AdminLayout> layout = RenderComponent<AdminLayout>(parameters =>
            parameters.Add(component => component.Body, builder => { }));

        layout.Find("#console-clock .pill").TextContent.Trim().Should().Be(Display.State(Strings, "YearEnded"));
        layout.Find("#console-clock").TextContent.Should().NotContain(Display.Duration(Snapshot.Run!.TimeLeftInYear));
    }

    [Fact]
    public void Without_a_run_the_header_has_no_clock()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId) with { RunId = null, Run = null };

        IRenderedComponent<AdminLayout> layout = RenderComponent<AdminLayout>(parameters =>
            parameters.Add(component => component.Body, builder => { }));

        layout.FindAll("#console-clock").Should().BeEmpty();
    }

    private IStringLocalizer<SharedStrings> Strings => Services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
