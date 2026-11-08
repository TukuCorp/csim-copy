using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Otc;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// One offer can go to several partners at once, and the first to accept takes it; the rest see it as
/// missed (catalog `OTCState_Missed`). The instruments are set aside once, so an offer the whole room
/// answers cannot sell them twice.
/// </summary>
public sealed class OtcMultiPartnerTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    private static (Simulation Simulation, OtcMarket Market, Company Seller, Unit BuyerA, Unit BuyerB, Unit Ai) Build()
    {
        Sector power = new("Power", 1m, TestSimulation.PowerMenu);
        Player human = new(1, "Nguyen Van A", PlayerKind.Human);
        Player other = new(2, "Tran Thi B", PlayerKind.Human);
        Player bot = new(3, "AI Unit 3", PlayerKind.Ai);
        Player third = new(4, "Le Van C", PlayerKind.Human);

        Company seller = CompanyWith(1, "Binh Minh Power", power, human, 1);
        Company buyerCompany = CompanyWith(2, "Da Trang Power", power, other, 2);
        Company secondBuyer = CompanyWith(3, "Song Xanh Power", power, third, 3);
        Company aiCompany = CompanyWith(4, "AI Power 1", power, bot, 4);

        Parameters parameters = TestSimulation.Parameters();
        TradingSystem system = new(1, "Vietnam ETS", parameters, [power], [seller, buyerCompany, secondBuyer, aiCompany]);
        Simulation simulation = Simulation.Create("Multi-partner OTC", 3, [system], [human, other, third, bot]);
        TestSimulation.Running(simulation);
        simulation.Ledger.Grant(seller, Vintage1, 10_000m);

        return (simulation, new OtcMarket(simulation), seller, simulation.FindUnit(2), simulation.FindUnit(3), simulation.FindUnit(4));
    }

    private static Company CompanyWith(int id, string name, Sector sector, Player owner, int unitId)
    {
        Company company = new(id, name, sector, owner, 1_000_000_000m, 0m);
        company.AddUnit(new Unit(
            unitId,
            name + " 1",
            company,
            1_000_000m,
            AbatementMenu.For(sector, 1_000_000m),
            40_000_000m));

        return company;
    }

    [Fact]
    public void One_offer_to_several_buyers_sets_the_instruments_aside_once()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, Unit buyerB, _) = Build();

        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);

        offers.Should().HaveCount(2);
        offers.Should().OnlyContain(offer => offer.State == OtcOfferState.Pending);
        offers.Select(offer => offer.GroupId).Distinct().Should().ContainSingle("both copies belong to one offer");
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(500m, "the same 500 tonnes are offered to each partner");
    }

    [Fact]
    public void The_first_buyer_to_accept_takes_it_and_the_others_miss_it()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, Unit buyerB, _) = Build();
        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);

        market.Accept(buyerB, offers[1].Id);

        offers[0].State.Should().Be(OtcOfferState.Missed, "another partner took the offer first");
        offers[1].State.Should().Be(OtcOfferState.Accepted);
        simulation.Ledger.Available(buyerB.Company, Vintage1).Should().Be(500m);
        simulation.Ledger.Available(buyerA.Company, Vintage1).Should().Be(0m);
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m);
    }

    [Fact]
    public void A_rejection_leaves_the_offer_open_for_the_other_partners()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, Unit buyerB, _) = Build();
        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);

        market.Reject(buyerA, offers[0].Id);

        offers[0].State.Should().Be(OtcOfferState.Rejected);
        offers[1].State.Should().Be(OtcOfferState.Pending);
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(500m, "the other partner may still take it");

        market.Accept(buyerB, offers[1].Id);

        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m);
    }

    [Fact]
    public void The_seller_withdraws_the_whole_offer_at_once()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, Unit buyerB, _) = Build();
        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);

        market.Cancel(simulation.FindUnit(1), offers[0].Id);

        offers.Should().OnlyContain(offer => offer.State == OtcOfferState.Cancelled);
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m);
    }

    [Fact]
    public void A_missed_offer_cannot_be_accepted_afterwards()
    {
        (Simulation simulation, OtcMarket market, _, Unit buyerA, Unit buyerB, _) = Build();
        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);
        market.Accept(buyerB, offers[1].Id);

        Action accept = () => market.Accept(buyerA, offers[0].Id);

        accept.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void An_offer_list_naming_an_ai_unit_is_refused_whole()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, _, Unit ai) = Build();

        Action send = () => market.Send(simulation.FindUnit(1), [buyerA, ai], Vintage1, price: 105m, volume: 500m);

        send.Should().Throw<InvalidOperationException>();
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m, "nothing was set aside for a refused offer");
    }

    [Fact]
    public void A_halt_releases_a_shared_offer_group_escrow_exactly_once()
    {
        (Simulation simulation, OtcMarket market, Company seller, Unit buyerA, Unit buyerB, _) = Build();

        IReadOnlyList<OtcOffer> offers = market.Send(simulation.FindUnit(1), [buyerA, buyerB], Vintage1, price: 105m, volume: 500m);

        market.CancelPending();

        offers.Should().OnlyContain(offer => offer.State == OtcOfferState.Cancelled);
        simulation.Ledger.Escrowed(seller, Vintage1).Should().Be(0m);
        simulation.Ledger.Available(seller, Vintage1).Should().Be(10_000m, "the one shared escrow comes back once, not once per copy");
    }
}
