using System.Text.Json;
using Bunit;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Labels that said something different from the figure under them, and text that reached the
/// screen without going through the resources, so a Vietnamese player read English feed keys.
/// </summary>
public sealed class ScreenLabelsTests : ScreenTestContext
{
    public ScreenLabelsTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void The_unit_table_says_whether_automatic_trading_is_on_or_off()
    {
        UnitView unit = View.Units[0];
        View = View with { Units = [unit with { AutoTrade = true }, unit with { Id = 2, Name = "Delta Unit 2", AutoTrade = false }] };

        IRenderedComponent<UnitInformation> page = RenderComponent<UnitInformation>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        string[] rows = [.. page.FindAll("tbody tr").Select(row => row.TextContent)];

        rows[0].Should().Contain(Localizer(Services)["AdminOn"].Value).And.NotContain(Localizer(Services)["Implemented"].Value);
        rows[1].Should().Contain(Localizer(Services)["AdminOff"].Value);
    }

    [Fact]
    public void The_system_report_shows_business_as_usual_emissions_beside_the_figure_net_of_abatement()
    {
        SystemTotals totals = View.System.ThisYear with { ForecastEmissions = 350_000_000m, EmissionsReduced = 50_000_000m, BusinessAsUsualEmissions = 400_000_000m };

        IReadOnlyList<SystemReportRow> rows = SystemReportRows.For(Localizer(Services), View.Currency, totals, totals, totalOffsetsAvailable: 0m);

        rows.Single(row => row.Label == Localizer(Services)["ForecastEmissionsForAllEconomicSectors"].Value).ThisYear.Should().Be(Display.Tonnes(400_000_000m));
        rows.Single(row => row.Label == Localizer(Services)["DifferenceBetweenForecastEmissionsAndEmissionsReduced"].Value)
            .ThisYear.Should().Be(Display.Tonnes(350_000_000m));
    }

    [Fact]
    public void The_system_report_shows_the_offsets_issued_and_the_total_the_scenario_makes_available()
    {
        SystemTotals thisYear = View.System.ThisYear with { OffsetsIssued = 20_000m };
        SystemTotals toDate = View.System.ThisYear with { OffsetsIssued = 45_000m };

        IReadOnlyList<SystemReportRow> rows = SystemReportRows.For(Localizer(Services), View.Currency, thisYear, toDate, totalOffsetsAvailable: 90_000m);

        SystemReportRow issued = rows.Single(row => row.Label == Localizer(Services)["OffsetsIssued"].Value);
        issued.ThisYear.Should().Be(Display.Tonnes(20_000m));
        issued.ToDate.Should().Be(Display.Tonnes(45_000m));
        rows.Single(row => row.Label == Localizer(Services)["TotalOffsetsAvailable"].Value)
            .ToDate.Should().Be(Display.Tonnes(90_000m), "the supply over the whole run is one figure, not a yearly one");
    }

    [Fact]
    public void System_info_lists_an_optional_rule_only_when_the_exercise_sets_it()
    {
        IRenderedComponent<SystemInfo> plain = RenderSystemInfo();

        plain.Markup.Should().NotContain(Localizer(Services)["CarbonPenaltyMultiplier"].Value);
        plain.Markup.Should().NotContain(Localizer(Services)["MarketOrderVariationLimitPercent"].Value);
        plain.Markup.Should().NotContain(Localizer(Services)["EmissionVariationRange"].Value);

        View = View with { System = View.System with { CarbonPenaltyMultiplier = 2m, MarketOrderVariationLimit = 0.05m, EmissionVariationRange = 0.03m } };

        IRenderedComponent<SystemInfo> set = RenderSystemInfo();

        set.Markup.Should().Contain(Localizer(Services)["CarbonPenaltyMultiplier"].Value);
        set.Markup.Should().Contain(Localizer(Services)["MarketOrderVariationLimitPercent"].Value);
        set.Markup.Should().Contain(Localizer(Services)["EmissionVariationRange"].Value);
    }

    [Fact]
    public void System_info_lists_the_offset_carry_over_limit_only_when_the_exercise_sets_one()
    {
        RenderSystemInfo().Markup.Should().NotContain(Localizer(Services)["OffsetCarryOverLimitPercent"].Value);

        View = View with { System = View.System with { OffsetCarryOverLimit = 0.05m } };

        RenderSystemInfo().Find("#info-offset-carry-over").TextContent.Should().Contain(Display.Percent(0.05m));
    }

    [Fact]
    public void System_info_shows_the_share_of_each_vintage_the_government_withholds()
    {
        View = View with { System = View.System with { GovernmentReservePercent = 0.1m } };

        RenderSystemInfo().Find("#info-government-reserve").TextContent.Should().Contain(Display.Percent(0.1m));
    }

    private IRenderedComponent<SystemInfo> RenderSystemInfo() =>
        RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

    [Fact]
    public void The_exchange_names_products_sides_and_order_types_in_the_readers_language()
    {
        using CultureScope culture = new("vi-VN");
        string vintage1 = $"{Localizer(Services)["Vintage"].Value} 1";

        IRenderedComponent<Exchange> page = RenderComponent<Exchange>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("#book-product option").Select(option => option.TextContent.Trim()).Should().Contain(vintage1).And.NotContain("Vintage 1");

        // The fixture's resting order: a limit sell of vintage 1.
        string orders = page.Find("#my-orders").TextContent;
        orders.Should().Contain(vintage1).And.Contain(Localizer(Services)["Sell"].Value).And.Contain(Localizer(Services)["Limit"].Value);
        orders.Should().NotContain("Vintage 1");
    }

    [Fact]
    public void The_otc_tables_name_the_product_and_the_offer_state_in_the_readers_language()
    {
        using CultureScope culture = new("vi-VN");

        IRenderedComponent<Otc> page = RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        string mine = page.Find("#my-offers").TextContent;
        mine.Should().Contain($"{Localizer(Services)["Vintage"].Value} 1").And.NotContain("Vintage 1");
        mine.Should().Contain(Localizer(Services)["OfferState_Pending"].Value).And.NotContain("Pending");
    }

    [Fact]
    public void My_trade_history_names_the_channel_and_product_in_the_readers_language()
    {
        using CultureScope culture = new("vi-VN");

        IRenderedComponent<Dashboard> page = RenderComponent<Dashboard>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        string history = page.Find("#my-trade-history").TextContent;
        history.Should().Contain(Localizer(Services)["ExchangeMarket"].Value).And.Contain($"{Localizer(Services)["Vintage"].Value} 1");
        history.Should().NotContain("Vintage 1");
    }

    [Fact]
    public void A_bot_is_marked_in_the_readers_language()
    {
        using CultureScope culture = new("vi-VN");

        Display.Unit("AI Cement 01", null, automated: true).Should().Be($"AI Cement 01 {Localizer(Services)["AiMark"].Value}");
        Localizer(Services)["AiMark"].Value.Should().NotBe("(AI)", "the mark is written for the Vietnamese screen");
    }

    [Fact]
    public void The_charts_title_their_axes_and_name_their_series_in_the_readers_language()
    {
        using CultureScope culture = new("vi-VN");

        using JsonDocument prices = JsonDocument.Parse(CarbonSim.Web.Player.Charts.Prices(View.Books, 3, 100m, Localizer(Services)));
        prices.RootElement.GetProperty("yAxis").GetProperty("name").GetString().Should().Be(Localizer(Services)["PerTonne"].Value);
        prices.RootElement.GetProperty("legend").GetProperty("data")[0].GetString().Should().Be($"{Localizer(Services)["Vintage"].Value} 1");
        prices.RootElement.GetProperty("series")[1].GetProperty("name").GetString()
            .Should().Be(Localizer(Services)["ProductClose_X", $"{Localizer(Services)["Vintage"].Value} 1"].Value);

        using JsonDocument macc = JsonDocument.Parse(CarbonSim.Web.Player.Charts.Macc(View.Units[0].Opportunities, 0m, Localizer(Services)));
        macc.RootElement.GetProperty("xAxis").GetProperty("name").GetString().Should().Be(Localizer(Services)["Tonnes"].Value);
        macc.RootElement.GetProperty("yAxis").GetProperty("name").GetString().Should().Be(Localizer(Services)["PerTonne"].Value);
        macc.RootElement.GetProperty("series")[0].GetProperty("name").GetString().Should().NotContain(" per tonne");
    }
}
