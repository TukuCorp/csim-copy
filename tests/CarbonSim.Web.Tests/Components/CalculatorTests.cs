using Bunit;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Components.Shared;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The original's gear menu holds a working calculator beside the rules (catalog
/// `ComplianceCostCalculator`): a price and a volume give the capital cost, set against what the
/// same tonnes would cost in penalties if they were left uncovered.
/// </summary>
public sealed class CalculatorTests : ScreenTestContext
{
    public CalculatorTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void The_calculator_starts_on_the_shortfall_at_the_last_trade()
    {
        IRenderedComponent<RulesPanel> panel = RenderComponent<RulesPanel>(parameters => parameters.Add(component => component.View, View));

        // 14,000 t short; vintage 1 last traded at 110; the penalty is 300 a tonne.
        panel.Find("#calc-cost").TextContent.Should().Contain(Display.Currency.Money(1_540_000m));
        panel.Find("#calc-penalty").TextContent.Should().Contain(Display.Currency.Money(4_200_000m));
    }

    [Fact]
    public void A_typed_price_and_volume_give_the_capital_cost()
    {
        IRenderedComponent<RulesPanel> panel = RenderComponent<RulesPanel>(parameters => parameters.Add(component => component.View, View));

        panel.Find("#calc-price").Change("120");
        panel.Find("#calc-volume").Change("1000");

        panel.Find("#calc-cost").TextContent.Should().Contain(Display.Currency.Money(120_000m));
        panel.Find("#calc-penalty").TextContent.Should().Contain(Display.Currency.Money(300_000m));
    }
}
