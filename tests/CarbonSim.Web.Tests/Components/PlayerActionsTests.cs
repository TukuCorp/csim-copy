using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// What the buttons do. Every action goes through the session, which is the registry's owner-checked
/// path, so these tests assert the call a component made rather than the engine it would have moved.
/// </summary>
public sealed class PlayerActionsTests : ScreenTestContext
{
    public PlayerActionsTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void Implement_asks_the_session_to_implement_the_chosen_project()
    {
        IRenderedComponent<Abatement> page = RenderComponent<Abatement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Contains("Implement", StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("implement:1:1");
    }

    [Fact]
    public void Place_bid_sends_the_bid_the_form_shows()
    {
        IRenderedComponent<Auction> page = RenderComponent<Auction>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Contains("Place bid", StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("bid:1:1:100:1000");
    }

    [Fact]
    public void Where_the_trainer_allows_it_a_player_puts_a_unit_on_autotrade_from_company_management()
    {
        View = View with { System = View.System with { AiTradeAssistance = true } };

        IRenderedComponent<CompanyManagement> page = RenderComponent<CompanyManagement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#autotrade button").Click();

        Session.Actions.Should().ContainSingle().Which.Should().StartWith($"autotrade:{View.Units[0].Id}:");
    }

    [Fact]
    public void Without_the_trainers_permission_company_management_offers_no_autotrade_control()
    {
        IRenderedComponent<CompanyManagement> page = RenderComponent<CompanyManagement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("#autotrade").Should().BeEmpty();
    }

    [Fact]
    public void A_seller_withdraws_a_pending_offer_from_the_otc_screen()
    {
        // Catalog "CancelOffer" / "Offer cancelled": the seller can take an offer back before it is answered.
        OtcOfferView mine = new(17, "Phu My 1", "Song Xanh", "Red River Power", "AI Power 1", ProductView.Allowance(1), 100m, 1_000m, 100_000m, "Pending", false, true);
        View = View with { MyOffers = [mine] };

        IRenderedComponent<Otc> page = RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#my-offers button").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("otc-cancel:17");
    }

    [Fact]
    public void A_pending_bid_is_listed_with_a_control_that_cancels_it()
    {
        // The original lists each bid in progress (vintage, price, volume) and offers "Cancel bid".
        View = View with
        {
            CurrentAuction = View.CurrentAuction! with { MyBids = [new MyBidView(1, 123m, 63_000m, 0m, 0m, 7)] },
        };

        IRenderedComponent<Auction> page = RenderComponent<Auction>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#pending-bids").TextContent.Should().Contain("63,000");
        page.Find("#pending-bids button").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("cancel-bid:7");
    }

    [Fact]
    public void A_pending_bid_cannot_be_cancelled_once_its_window_has_shut()
    {
        // The control is only live while the window is open; a shut window leaves it disabled.
        View = View with
        {
            AuctionOpen = false,
            CurrentAuction = View.CurrentAuction! with { MyBids = [new MyBidView(1, 123m, 63_000m, 0m, 0m, 7)] },
        };

        IRenderedComponent<Auction> page = RenderComponent<Auction>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#pending-bids").TextContent.Should().Contain("63,000");
        page.Find("#pending-bids button").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Place_order_sends_the_order_the_form_shows()
    {
        IRenderedComponent<Exchange> page = RenderComponent<Exchange>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Contains("Place order", StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("order:1:Vintage 1:Buy:Limit:1000:100::AllowPartial");
    }

    [Fact]
    public void Cancel_order_names_the_order_and_its_unit()
    {
        IRenderedComponent<Exchange> page = RenderComponent<Exchange>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Trim() == "Cancel").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("cancel:1:11");
    }

    [Fact]
    public void Send_offer_sends_it_to_the_named_unit()
    {
        IRenderedComponent<Otc> page = RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Contains("Send offer", StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("otc-offer:1:99:Vintage 1:100:1000");
    }

    [Fact]
    public void Accepting_an_offer_answers_it_for_the_players_own_unit()
    {
        IRenderedComponent<Otc> page = RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("button").First(button => button.TextContent.Trim() == "Accept").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("otc-answer:1:7:True");
    }

    [Fact]
    public void Sending_a_message_posts_what_was_typed()
    {
        IRenderedComponent<Messages> page = RenderComponent<Messages>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("textarea").Change("hello");
        page.FindAll("button").First(button => button.TextContent.Contains("Send", StringComparison.Ordinal)).Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("message:hello");
    }
}
