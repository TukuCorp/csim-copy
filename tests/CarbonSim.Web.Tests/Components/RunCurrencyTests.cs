using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Currency per exercise on the screens (admin #38): a run's pages render inside the run's
/// currency, so every money figure the formatters write carries the exercise's code.
/// </summary>
public sealed class RunCurrencyTests : ScreenTestContext
{
    public RunCurrencyTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    private sealed class MoneyProbe : ComponentBase
    {
        [Parameter] public decimal Amount { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.AddContent(0, Display.Money(Amount));
        }
    }

    [Fact]
    public void Content_inside_the_run_currency_renders_money_in_the_exercise_currency()
    {
        IRenderedComponent<RunCurrency> cut = RenderComponent<RunCurrency>(parameters => parameters
            .Add(currency => currency.Code, "EUR")
            .Add(currency => currency.Symbol, "\u20AC")
            .AddChildContent<MoneyProbe>(probe => probe.Add(probe => probe.Amount, 1_250_000m)));

        cut.Markup.Should().Contain("1,250,000 EUR");
    }

    [Fact]
    public void The_dashboard_shows_money_in_the_exercise_currency()
    {
        View = View with { System = View.System with { CurrencyCode = "EUR", CurrencySymbol = "\u20AC" } };

        IRenderedComponent<RunCurrency> cut = RenderComponent<RunCurrency>(parameters => parameters
            .Add(currency => currency.Code, View.System.CurrencyCode)
            .Add(currency => currency.Symbol, View.System.CurrencySymbol)
            .AddChildContent<Dashboard>(page => page
                .AddCascadingValue(Snapshot)
                .Add(dashboard => dashboard.SimulationId, SimulationId)));

        cut.Markup.Should().Contain("EUR");
        cut.Markup.Should().NotContain("USD");
    }
}
