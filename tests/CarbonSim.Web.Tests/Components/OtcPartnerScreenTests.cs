using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;
using Microsoft.AspNetCore.Components;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The player's OTC screen sends one offer to several partners, and lists the offers another partner
/// accepted first as missed.
/// </summary>
public sealed class OtcPartnerScreenTests : ScreenTestContext
{
    public OtcPartnerScreenTests()
    {
        View = PlayerViewFixture.Sample(SimulationId) with
        {
            Counterparties =
            [
                new CounterpartyView(9, "Song Xanh Unit 1", "Song Xanh Power", "Power", Automated: false),
                new CounterpartyView(99, "Red River Unit 1", "Red River Power", "Power", Automated: false),
            ],
        };
    }

    [Fact]
    public void The_offer_form_sends_to_every_partner_that_is_chosen()
    {
        IRenderedComponent<Otc> page = Render();

        page.Find("#counterparty-unit").TriggerEvent("onchange", new ChangeEventArgs { Value = new[] { "9", "99" } });
        ClickButton(page, "SendOffer");

        Session.Actions.Should().ContainSingle().Which.Should().StartWith("otc-offer:1:9,99:Vintage 1:");
    }

    [Fact]
    public void With_no_unit_chosen_nothing_can_be_sent()
    {
        IRenderedComponent<Otc> page = Render();

        page.Find("#counterparty-unit").TriggerEvent("onchange", new ChangeEventArgs { Value = Array.Empty<string>() });
        page.SetParametersAndRender(parameters => parameters.Add(component => component.SimulationId, SimulationId));

        // A refresh must neither choose a partner the player cleared nor let an offer go to nobody,
        // which would only bring back the engine's untranslated refusal.
        page.Find("#send-offer").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void An_offer_another_partner_took_first_is_listed_as_missed()
    {
        View = View with
        {
            MissedOffers =
            [
                new OtcOfferView(
                    12,
                    "Red River Unit 1",
                    "Delta Unit 1",
                    "Red River Power",
                    "Delta Power",
                    ProductView.Allowance(1),
                    110m,
                    1_000m,
                    110_000m,
                    "Missed",
                    IAmBuyer: true,
                    IAmSeller: false),
            ],
        };

        IRenderedComponent<Otc> page = Render();

        page.Find("#missed-offers").TextContent.Should().Contain("Missed: another partner accepted");
        page.Find("#missed-offers").TextContent.Should().Contain("Red River Power");
    }

    private IRenderedComponent<Otc> Render() =>
        RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

    private void ClickButton(IRenderedComponent<Otc> page, string key)
    {
        string label = Localizer(Services)[key].Value;

        page.FindAll("button").First(button => button.TextContent.Contains(label, StringComparison.Ordinal)).Click();
    }
}
