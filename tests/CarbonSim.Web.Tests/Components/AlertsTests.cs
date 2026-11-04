using Bunit;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The original raises an alert over whatever screen is open when an auction ends or an offer
/// arrives, so a player on the exchange page still learns what the auction did. These pin that the
/// alert comes once, for something new, and goes when dismissed.
/// </summary>
public sealed class AlertsTests : ScreenTestContext
{
    public AlertsTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void An_auction_that_clears_while_the_player_is_elsewhere_raises_an_alert_with_the_result()
    {
        IRenderedComponent<Alerts> alerts = RenderComponent<Alerts>(parameters => parameters.Add(component => component.View, View));

        alerts.FindAll(".alert").Should().BeEmpty("what had cleared before the screen opened is not news");

        AuctionView second = View.Auctions[0] with { Sequence = 2, MyBids = [new MyBidView(1, 120m, 30_000m, 30_000m, 3_300_000m)] };
        PlayerView later = View with { Auctions = [View.Auctions[0], second] };
        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, later));

        string text = alerts.Find(".alert").TextContent;
        text.Should().Contain("30,000").And.Contain(Display.Currency.Money(3_300_000m));

        alerts.Find(".alert button").Click();
        alerts.FindAll(".alert").Should().BeEmpty("a dismissed alert stays dismissed");
    }

    [Fact]
    public void The_auction_ended_alert_lists_each_bid_by_vintage()
    {
        IRenderedComponent<Alerts> alerts = RenderComponent<Alerts>(parameters => parameters.Add(component => component.View, View));

        AuctionView second = View.Auctions[0] with
        {
            Sequence = 2,
            MyBids =
            [
                new MyBidView(1, 120m, 30_000m, 30_000m, 3_300_000m),
                new MyBidView(2, 101m, 5_000m, 0m, 0m),
            ],
        };
        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, View with { Auctions = [View.Auctions[0], second] }));

        IReadOnlyList<string> rows = [.. alerts.FindAll(".alert table tbody tr").Select(row => row.TextContent)];

        rows.Should().HaveCount(2, "one row per bid, as the original's modal lists them");
        rows[0].Should().Contain($"{Localizer(Services)["Vintage"].Value} 1").And.Contain("30,000").And.Contain(Display.Currency.Money(3_300_000m));
        rows[1].Should().Contain($"{Localizer(Services)["Vintage"].Value} 2").And.Contain("5,000");
    }

    [Fact]
    public void An_auction_that_opens_while_the_screen_is_up_raises_an_alert_that_links_to_the_auction()
    {
        PlayerView before = View with { AuctionOpen = false, Auction = 2 };
        IRenderedComponent<Alerts> alerts = RenderComponent<Alerts>(parameters => parameters.Add(component => component.View, before));

        alerts.FindAll(".alert").Should().BeEmpty();

        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, before with { AuctionOpen = true, TimeToAuctionClose = TimeSpan.FromMinutes(3) }));

        alerts.Find(".alert-auction-open").TextContent.Should().Contain(Localizer(Services)["AuctionOpenedAlert", 2, 1].Value);
        alerts.Find(".alert-auction-open a").GetAttribute("href").Should().EndWith("/auction");
    }

    [Fact]
    public void An_auction_about_to_close_raises_one_warning()
    {
        PlayerView open = View with { AuctionOpen = true, Auction = 2, TimeToAuctionClose = TimeSpan.FromMinutes(2) };
        IRenderedComponent<Alerts> alerts = RenderComponent<Alerts>(parameters => parameters.Add(component => component.View, open));

        alerts.FindAll(".alert-auction-closing").Should().BeEmpty("two minutes is not closing soon");

        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, open with { TimeToAuctionClose = TimeSpan.FromSeconds(25) }));
        alerts.Find(".alert-auction-closing").TextContent.Should().Contain(Localizer(Services)["AuctionClosingSoonAlert", 2, 1].Value);

        alerts.Find(".alert-auction-closing button").Click();
        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, open with { TimeToAuctionClose = TimeSpan.FromSeconds(10) }));
        alerts.FindAll(".alert-auction-closing").Should().BeEmpty("the warning comes once per auction");

        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, open with { AuctionOpen = false }));
        alerts.FindAll(".alert-auction-open, .alert-auction-closing").Should().BeEmpty("a closed window has nothing left to warn about");
    }

    [Fact]
    public void A_new_offer_raises_an_alert_that_links_to_the_otc_market()
    {
        PlayerView before = View with { OffersToAnswer = [] };
        IRenderedComponent<Alerts> alerts = RenderComponent<Alerts>(parameters => parameters.Add(component => component.View, before));

        OtcOfferView offer = new(41, "Song Xanh", "Phu My 1", "AI Power 1", "Red River Power", ProductView.Allowance(1), 100m, 1_000m, 100_000m, "Pending", true, false);
        alerts.SetParametersAndRender(parameters => parameters.Add(component => component.View, before with { OffersToAnswer = [offer] }));

        alerts.Find(".alert a").GetAttribute("href").Should().EndWith("/otc");
    }
}
