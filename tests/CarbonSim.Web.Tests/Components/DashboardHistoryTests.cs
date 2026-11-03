using AngleSharp.Dom;
using Bunit;
using CarbonSim.Web.Components.Pages;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The dashboard's histories are the player's own: one auction row per bid the company placed,
/// with what it bid, what the lot cleared at, what it won and what it paid (the original's Year,
/// Auc #, Vintage, You Bid, Bid Vol, Cleared At, You Won, You Paid), and its own trades with the
/// side it was on and what they cost.
/// </summary>
public sealed class DashboardHistoryTests : ScreenTestContext
{
    public DashboardHistoryTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void My_auction_history_has_one_row_per_own_bid()
    {
        IRenderedComponent<Dashboard> page = Render();

        Cells(page, "#my-auction-history").Should().Equal("1", "1", "1", "105.00", "20,000", "100.00", "20,000", "2,000,000");
    }

    [Fact]
    public void My_trade_history_says_which_side_the_company_was_on_and_what_it_cost()
    {
        IRenderedComponent<Dashboard> page = Render();

        List<string> cells = Cells(page, "#my-trade-history");

        cells.Should().Contain(Localizer(Services)["Buy"].Value);
        cells.Should().Contain("11,000");
        cells.Should().Contain("Red River Power");
    }

    [Fact]
    public void My_trade_history_has_one_row_per_order_with_what_was_asked_and_what_it_did()
    {
        IRenderedComponent<Dashboard> page = Render();
        Microsoft.Extensions.Localization.IStringLocalizer<CarbonSim.Web.Resources.SharedStrings> strings = Localizer(Services);

        page.Find("#my-trade-history").QuerySelectorAll("thead th").Select(cell => cell.TextContent.Trim()).Should().Equal(
            strings["Year"].Value,
            strings["Channel"].Value,
            strings["Vintage"].Value,
            strings["Offset"].Value,
            strings["OrderType"].Value,
            strings["BuySell"].Value,
            strings["PartialFillsAccepted"].Value,
            strings["LimitPrice"].Value,
            strings["TargetVolume"].Value,
            strings["Cost"].Value,
            strings["Filled"].Value,
            strings["Status"].Value,
            strings["Counterparty"].Value);

        List<List<string>> rows = Rows(page);

        rows.Should().HaveCount(4);
        rows[0].Should().Equal(
            "1", strings["ExchangeMarket"].Value, strings["Vintage"].Value + " 1", "-", strings["Limit"].Value, strings["Buy"].Value, strings["Yes"].Value, "110.00", "150", "11,000", "100",
            strings["OrderState_PartiallyFilled"].Value, "Red River Power");
        rows[1].Should().Equal(
            "1", strings["ExchangeMarket"].Value, "-", strings["Yes"].Value, strings["Market"].Value, strings["Sell"].Value, strings["No"].Value, "-", "50", "0", "0",
            strings["OrderState_Cancelled"].Value, "-");
        rows[2][4].Should().Be(strings["StopLoss"].Value);
        rows[2][6].Should().Be(strings["ImmediateOrCancel"].Value);
        rows[2][7].Should().Be("95.00", "a stop order waits on its stop price");
        rows[3][1].Should().Be(strings["OtcMarket"].Value);
        rows[3][11].Should().Be(strings["OfferState_Rejected"].Value);
    }

    [Fact]
    public void An_empty_history_says_so()
    {
        View = View with { MyOrders = [] };

        Render().FindAll("#my-trade-history").Should().BeEmpty();
    }

    [Fact]
    public void Order_rows_read_in_Vietnamese()
    {
        using CultureScope vietnamese = new("vi-VN");

        List<List<string>> rows = Rows(Render());

        rows[0][5].Should().Be("Mua");
        rows[1][11].Should().NotBe("Cancelled");
    }

    private static List<List<string>> Rows(IRenderedComponent<Dashboard> page) =>
    [
        .. page.Find("#my-trade-history").QuerySelectorAll("tbody tr")
            .Select(row => row.QuerySelectorAll("td").Select(Plain).ToList()),
    ];

    private IRenderedComponent<Dashboard> Render() =>
        RenderComponent<Dashboard>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

    private static List<string> Cells(IRenderedComponent<Dashboard> page, string table) =>
        [.. page.Find(table).QuerySelectorAll("tbody td").Select(cell => Plain(cell))];

    // Money cells carry the currency code; the figures are what the test is about.
    private static string Plain(IElement cell) => cell.TextContent.Replace(" USD", string.Empty, StringComparison.Ordinal).Trim();
}
