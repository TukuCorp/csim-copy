using Bunit;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Components.Shared;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The original's top bar names the unit being played, says which auction of the year it is, and
/// gives the overdraft with the rate it is charged at (catalog `UnitName`, `AuctionNumber`,
/// `AvailableOverdraft_X_Y`).
/// </summary>
public sealed class TopBarTests : ScreenTestContext
{
    public TopBarTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void The_top_bar_names_the_unit_and_the_auction_of_the_year()
    {
        IRenderedComponent<TopBar> bar = RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot));

        string identity = bar.Find(".topbar-identity").TextContent;

        identity.Should().Contain("Delta Unit 1");
        identity.Should().Contain(Localizer(Services)["Auction_X", View.Auction].Value);
    }

    [Fact]
    public void The_overdraft_is_given_with_its_interest_rate()
    {
        IRenderedComponent<TopBar> bar = RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot));

        string overdraft = bar.Find("#topbar-overdraft").TextContent;

        overdraft.Should().Contain(Display.Currency.Money(View.Finance.AvailableOverdraft));
        overdraft.Should().Contain(Display.Percent(View.System.OverdraftInterestRate));
    }

    [Fact]
    public void Under_an_unlimited_budget_the_overdraft_reads_unlimited_rather_than_a_figure()
    {
        View = View with { System = View.System with { UnlimitedBudget = true } };
        IRenderedComponent<TopBar> bar = RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot));

        bar.Find("#topbar-overdraft").TextContent.Trim().Should().Be(Localizer(Services)["UnlimitedCredit"].Value);
    }
}
