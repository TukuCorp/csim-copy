using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// One OTC offer sent to several partners at once (audit G3; catalog `OTCState_Missed`): the seller's
/// instruments are set aside once, the first partner to accept takes the whole offer, and every other
/// partner's copy is then missed. The seller is Cement (unit 4); the partners are the two power units
/// of the other human company (units 1 and 2).
/// </summary>
public sealed class OtcOfferToSeveralTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    private static (Simulation Simulation, OtcMarket Otc) Build()
    {
        Simulation simulation = TestSimulation.Build();
        TestSimulation.Running(simulation);
        simulation.Ledger.Grant(simulation.FindCompany(2), Vintage1, 1_000m);

        return (simulation, new OtcMarket(simulation));
    }

    private static IReadOnlyList<OtcOffer> SendToBoth(Simulation simulation, OtcMarket otc) =>
        otc.Send(simulation.FindUnit(4), [simulation.FindUnit(1), simulation.FindUnit(2)], Vintage1, price: 105m, volume: 200m);

    [Fact]
    public void Each_partner_gets_a_copy_and_the_instruments_are_set_aside_once()
    {
        (Simulation simulation, OtcMarket otc) = Build();

        IReadOnlyList<OtcOffer> offers = SendToBoth(simulation, otc);

        offers.Select(offer => offer.Buyer.Id).Should().Equal(1, 2);
        offers.Should().OnlyContain(offer => offer.State == OtcOfferState.Pending);
        offers.Select(offer => offer.GroupId).Distinct().Should().ContainSingle();
        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(200m, "the same 200 t are offered to both");
    }

    [Fact]
    public void Once_one_partner_accepts_the_others_have_missed_it()
    {
        (Simulation simulation, OtcMarket otc) = Build();
        IReadOnlyList<OtcOffer> offers = SendToBoth(simulation, otc);

        otc.Accept(simulation.FindUnit(2), offers[1].Id);

        offers[1].State.Should().Be(OtcOfferState.Accepted);
        offers[0].State.Should().Be(OtcOfferState.Missed);
        simulation.Ledger.Available(simulation.FindCompany(1), Vintage1).Should().Be(200m);
        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(0m);
        simulation.Ledger.Available(simulation.FindCompany(2), Vintage1).Should().Be(800m, "the tonnes moved once");

        Action late = () => otc.Accept(simulation.FindUnit(1), offers[0].Id);
        late.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void One_partner_declining_leaves_the_offer_open_to_the_others()
    {
        (Simulation simulation, OtcMarket otc) = Build();
        IReadOnlyList<OtcOffer> offers = SendToBoth(simulation, otc);

        otc.Reject(simulation.FindUnit(1), offers[0].Id);

        offers[0].State.Should().Be(OtcOfferState.Rejected);
        offers[1].State.Should().Be(OtcOfferState.Pending);
        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(200m, "the other partner may still take it");

        otc.Reject(simulation.FindUnit(2), offers[1].Id);

        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(0m, "nobody is left to take it");
        simulation.Ledger.Available(simulation.FindCompany(2), Vintage1).Should().Be(1_000m);
    }

    [Fact]
    public void The_seller_withdrawing_one_copy_withdraws_the_offer_from_everyone()
    {
        (Simulation simulation, OtcMarket otc) = Build();
        IReadOnlyList<OtcOffer> offers = SendToBoth(simulation, otc);

        otc.Cancel(simulation.FindUnit(4), offers[0].Id);

        offers.Should().OnlyContain(offer => offer.State == OtcOfferState.Cancelled);
        simulation.Ledger.Available(simulation.FindCompany(2), Vintage1).Should().Be(1_000m);
    }

    [Fact]
    public void A_halt_hands_the_instruments_back_once()
    {
        (Simulation simulation, OtcMarket otc) = Build();
        SendToBoth(simulation, otc);

        otc.CancelPending();

        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(0m);
        simulation.Ledger.Available(simulation.FindCompany(2), Vintage1).Should().Be(1_000m);
    }

    [Fact]
    public void The_same_partner_twice_or_no_partner_at_all_is_refused()
    {
        (Simulation simulation, OtcMarket otc) = Build();

        Action twice = () => otc.Send(simulation.FindUnit(4), [simulation.FindUnit(1), simulation.FindUnit(1)], Vintage1, 105m, 200m);
        Action none = () => otc.Send(simulation.FindUnit(4), [], Vintage1, 105m, 200m);

        twice.Should().Throw<ArgumentException>();
        none.Should().Throw<ArgumentException>();
        simulation.Ledger.Escrowed(simulation.FindCompany(2), Vintage1).Should().Be(0m);
    }

    [Fact]
    public void A_save_keeps_the_copies_together()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        run.Clock.Start();
        simulation.Ledger.Grant(simulation.FindCompany(2), Vintage1, 1_000m);
        IReadOnlyList<OtcOffer> offers = run.Otc.Send(simulation.FindUnit(4), [simulation.FindUnit(1), simulation.FindUnit(2)], Vintage1, 105m, 200m);

        RestoredSimulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider());
        restored.Otc.Accept(restored.Simulation.FindUnit(1), offers[0].Id);

        restored.Otc.Offers.Single(offer => offer.Id == offers[1].Id).State.Should().Be(OtcOfferState.Missed);
    }
}
