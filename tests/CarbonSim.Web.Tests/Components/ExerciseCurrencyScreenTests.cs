using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// A run whose exercise names its own currency (console #38) is read and typed in it on the player's
/// screens and on the console, whatever the host shows: the figures carry the exercise's sign and
/// code, and a price typed in it reaches the session in the engine's unit. At 25,000 dong to the
/// unit, 2,600,000 dong is 104.
/// </summary>
public sealed class ExerciseCurrencyScreenTests : ScreenTestContext
{
    private static readonly CurrencyDisplay Dong = CurrencyDisplay.For(Rules("VND", "₫", 25_000m), CurrencyDisplay.UsdDefault);

    private readonly CultureScope _culture = new("en-US");

    public ExerciseCurrencyScreenTests()
    {
        View = PlayerViewFixture.Sample(SimulationId) with { Currency = Dong };
    }

    [Fact]
    public void The_top_bar_and_the_system_info_show_the_exercises_currency()
    {
        RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot)).Markup.Should().Contain(Dong.Money(View.Finance.Capital)).And.Contain("₫");

        string system = Render<SystemInfo>().Markup;

        system.Should().Contain(Dong.Money(View.System.PenaltyPerTonne));
        system.Should().NotContain(" USD", "nothing on a dong exercise is written in the host's dollars");
    }

    [Fact]
    public void An_order_price_typed_in_the_exercises_currency_reaches_the_session_in_the_engines_unit()
    {
        IRenderedComponent<Exchange> page = Render<Exchange>();

        page.Find("#order-price").ParentElement!.TextContent.Should().Contain("VND");
        page.Find("#order-price").Change("2,600,000");
        page.FindAll("button").First(button => button.TextContent.Contains(Localizer(Services)["PlaceOrder"].Value, StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("order:1:Vintage 1:Buy:Limit:1000:104::AllowPartial");
    }

    [Fact]
    public void A_view_that_names_no_currency_is_written_in_the_hosts()
    {
        View = PlayerViewFixture.Sample(SimulationId);

        View.Currency.Should().BeSameAs(Display.Currency);
        RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot)).Markup.Should().Contain(Display.Currency.Money(View.Finance.Capital));
    }

    private IRenderedComponent<TComponent> Render<TComponent>()
        where TComponent : Microsoft.AspNetCore.Components.IComponent =>
        RenderComponent<TComponent>(
            ComponentParameter.CreateCascadingValue(null, Snapshot),
            ComponentParameter.CreateParameter("SimulationId", SimulationId));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _culture.Dispose();
        }

        base.Dispose(disposing);
    }

    internal static Parameters Rules(string code, string? symbol, decimal rate) => new()
    {
        Cap = 1m,
        FreeAllocationShare = 0.9m,
        Years = 1,
        PenaltyAllowanceDebit = 1m,
        AuctionsPerYear = 1,
        YearLength = TimeSpan.FromMinutes(10),
        AuctionDuration = TimeSpan.FromMinutes(1),
        VolatilityBand = 0.1m,
        OverdraftInterestRate = 0m,
        CurrencyCode = code,
        CurrencySymbol = symbol,
        ExchangeRate = rate,
    };
}

/// <summary>The console's side of the same: a run's figures are written in its exercise's currency.</summary>
public sealed class ExerciseCurrencyConsoleTests : AdminScreenTestContext
{
    private static readonly CurrencyDisplay Euro = CurrencyDisplay.For(ExerciseCurrencyScreenTests.Rules("EUR", "€", 1m), CurrencyDisplay.UsdDefault);

    [Fact]
    public void The_run_page_writes_the_rules_in_the_exercises_currency_and_names_it()
    {
        using CultureScope culture = new("en-US");
        AdminSnapshot snapshot = AdminViewFixture.Sample(SimulationId);
        snapshot = snapshot with { Run = snapshot.Run! with { Currency = Euro } };
        Snapshot = snapshot;

        string markup = RenderComponent<AdminRun>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId)).Markup;

        markup.Should().Contain(Euro.Money(snapshot.Run!.Parameters.PenaltyPerTonne));
        markup.Should().Contain("€").And.Contain("EUR");
    }
}
