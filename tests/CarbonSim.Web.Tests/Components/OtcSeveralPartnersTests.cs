using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The OTC screen for one offer to several partners (audit G3): the counterparty list takes more than
/// one unit, and an offer another partner took first shows to the one who missed it.
/// </summary>
public sealed class OtcSeveralPartnersTests : ScreenTestContext
{
    public OtcSeveralPartnersTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
        View = View with
        {
            Counterparties =
            [
                .. View.Counterparties,
                new CounterpartyView(98, "Song Lam Unit 1", "Song Lam Power", "Power", Automated: false),
            ],
        };
    }

    [Fact]
    public void An_offer_goes_to_every_unit_chosen()
    {
        IRenderedComponent<Otc> page = Render();

        page.Find("#counterparty-unit").HasAttribute("multiple").Should().BeTrue();
        page.Find("#counterparty-unit").Change(new[] { "99", "98" });
        page.Find("#send-offer").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("otc-offer:1:99,98:Vintage 1:100:1000");
    }

    [Fact]
    public void With_no_unit_chosen_nothing_can_be_sent()
    {
        IRenderedComponent<Otc> page = Render();

        page.Find("#counterparty-unit").Change(Array.Empty<string>());
        page.SetParametersAndRender(parameters => parameters.Add(component => component.SimulationId, SimulationId));

        // A refresh must neither choose a partner the player cleared nor let an offer go to nobody,
        // which would only bring back the engine's untranslated refusal.
        page.Find("#send-offer").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void An_offer_another_partner_took_first_is_shown_as_missed()
    {
        OtcOfferView missed = new(
            7, "Red River Unit 1", "Delta Unit 1", "Red River Power", "Delta Power", ProductView.Allowance(1),
            110m, 100m, 11_000m, "Missed", IAmBuyer: true, IAmSeller: false);
        View = View with { OffersReceived = [missed] };

        IRenderedComponent<Otc> page = Render();

        page.Find("#offers-received").TextContent.Should().Contain(Display.OfferState("Missed", Localizer(Services)));
    }

    private IRenderedComponent<Otc> Render() =>
        RenderComponent<Otc>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));
}
