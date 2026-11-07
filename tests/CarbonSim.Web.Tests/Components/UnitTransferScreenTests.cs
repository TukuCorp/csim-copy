using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// I6 on the player's Company Management: a company with more than one unit sees each unit's share
/// of what the company holds, and can move allowances or offsets from one unit to another. A
/// one-unit company sees neither, because there is nowhere to move anything to.
/// </summary>
public sealed class UnitTransferScreenTests : ScreenTestContext
{
    public UnitTransferScreenTests()
    {
        PlayerView sample = PlayerViewFixture.Sample(SimulationId);

        View = sample with
        {
            Units = [.. sample.Units, sample.Units[0] with { Id = 2, Name = "Delta Unit 2" }],
            UnitHoldings =
            [
                new UnitHoldingView(
                    1,
                    "Delta Unit 1",
                    100_000m,
                    [
                        new HoldingView(ProductView.Allowance(1), 81_000m, 0m),
                        new HoldingView(ProductView.Offset, 2_000m, 0m),
                    ]),
                new UnitHoldingView(
                    2,
                    "Delta Unit 2",
                    60_000m,
                    [new HoldingView(ProductView.Allowance(1), 20_000m, 0m)]),
            ],
        };
    }

    [Fact]
    public void A_two_unit_company_sees_each_units_share_of_what_it_holds()
    {
        IRenderedComponent<CompanyManagement> page = Page();

        page.Find("#unit-holdings-table").Should().NotBeNull();
        page.Markup.Should().Contain("Delta Unit 1");
        page.Markup.Should().Contain("Delta Unit 2");
        page.Find("#unit-holdings-table").TextContent.Should().Contain("83,000");
        page.Find("#unit-holdings-table").TextContent.Should().Contain("20,000");
    }

    [Fact]
    public void The_transfer_form_opens_on_the_first_two_units_and_sends_what_was_typed()
    {
        IRenderedComponent<CompanyManagement> page = Page();

        page.Find("#transfer-volume").Change("5000");
        page.Find("#transfer-submit").Click();

        Session.Actions.Should().Contain("transfer:1:2:Offset:5000");
    }

    [Fact]
    public void A_one_unit_company_sees_no_transfer_card()
    {
        View = View with { UnitHoldings = [] };

        IRenderedComponent<CompanyManagement> page = Page();

        page.FindAll("#unit-holdings-table").Should().BeEmpty();
    }

    private IRenderedComponent<CompanyManagement> Page() =>
        RenderComponent<CompanyManagement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));
}
