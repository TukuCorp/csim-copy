using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The Abatement screen offers each of the company's units a temporary shutdown for the year: it
/// emits nothing and earns nothing, so it is the last lever after abatement and the market.
/// </summary>
public sealed class ShutdownScreenTests : ScreenTestContext
{
    public ShutdownScreenTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void A_running_unit_can_be_shut_down_for_the_year()
    {
        IRenderedComponent<Abatement> page = Render();

        page.Find("#shutdown-1").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("shutdown:1");
    }

    [Fact]
    public void A_unit_already_shut_down_shows_so_and_offers_no_button()
    {
        View = View with { Units = [View.Units[0] with { ShutDownThisYear = true }] };

        IRenderedComponent<Abatement> page = Render();

        page.FindAll("#shutdown-1").Should().BeEmpty();
        page.Find("#shutdown-units").TextContent.Should().Contain(Localizer(Services)["Shutdown"].Value);
    }

    private IRenderedComponent<Abatement> Render() =>
        RenderComponent<Abatement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));
}
