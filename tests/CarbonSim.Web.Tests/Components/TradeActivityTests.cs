using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The original's Trade Activity panel counts the orders the product's book has accepted, adds up
/// the volume of every trade in it rather than the last ten shown, and stamps each of the last
/// trades with its date in the year (catalog `OrdersAccepted`, `TotalVolume`, `LastTrades`).
/// </summary>
public sealed class TradeActivityTests : ScreenTestContext
{
    [Fact]
    public void Trade_activity_counts_accepted_orders_and_all_the_volume_and_dates_each_trade()
    {
        PlayerView sample = PlayerViewFixture.Sample(SimulationId);
        ProductBookView book = sample.Books[0];
        TradeRow trade = book.RecentTrades[0] with { AtYearOffset = TimeSpan.FromMinutes(5) };
        View = sample with
        {
            Books = [book with { RecentTrades = [trade], OrdersAccepted = 7, TotalVolume = 12_345m }, .. sample.Books.Skip(1)],
        };

        IRenderedComponent<Exchange> page = RenderComponent<Exchange>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#orders-accepted").TextContent.Trim().Should().Be("7");
        page.Find("#total-volume").TextContent.Trim().Should().Be(Display.Tonnes(12_345m), "every trade in the book, not the last ten listed");
        page.Find("#last-trades").TextContent.Should().Contain(Display.VirtualDate(TimeSpan.FromMinutes(5), View.System.YearLength));
    }
}
