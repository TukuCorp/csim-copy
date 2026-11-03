using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Otc;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// The figures behind the exchange screen's strip, one product at a time: where a vintage has cleared
/// at auction (each vintage clears on its own), and the highest price among the OTC offers still open.
/// </summary>
public sealed class MarketSummaryTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);
    private static readonly Product Vintage2 = Product.Allowance(2);

    [Fact]
    public void A_vintage_s_auction_prices_read_only_that_vintage_s_clearings()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);
        Unit unit = simulation.FindUnit(1);

        decimal first = Clear(schedule.ForSection(1, 1), unit, vintage1Price: 150m, vintage2Price: 130m);
        decimal second = Clear(schedule.ForSection(1, 2), unit, vintage1Price: 120m, vintage2Price: 135m);

        first.Should().NotBe(second, "the test needs two different clearings to tell low from high");

        AuctionPriceSummary vintage1 = schedule.PricesFor(1)!;

        vintage1.Low.Should().Be(Math.Min(first, second));
        vintage1.High.Should().Be(Math.Max(first, second));
        vintage1.Cleared.Should().Be(second, "the last clearing, not the highest");
        vintage1.Average.Should().Be((first + second) / 2m);

        schedule.PricesFor(2)!.High.Should().BeLessThan(first, "vintage 2 cleared on its own lower bids");
    }

    [Fact]
    public void An_auction_that_sold_nothing_of_a_vintage_does_not_count()
    {
        Simulation simulation = TestSimulation.Build(forwardVintageShare: 0.20m);
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);
        Unit unit = simulation.FindUnit(1);

        schedule.PricesFor(1).Should().BeNull("nothing has cleared yet");

        Auction auction = schedule.ForSection(1, 1);
        auction.PlaceBid(unit, 1, 150m, 500_000m);
        auction.Clear();

        schedule.PricesFor(1).Should().NotBeNull();
        schedule.PricesFor(2).Should().BeNull("the forward lot drew no bids");
    }

    [Fact]
    public void The_otc_best_bid_is_the_highest_price_among_the_offers_still_open_for_that_product()
    {
        Simulation simulation = TestSimulation.Build();
        TestSimulation.Running(simulation);
        Unit seller = simulation.FindUnit(1);
        Unit buyer = simulation.FindUnit(4);
        OtcMarket otc = new(simulation);
        simulation.Ledger.Grant(seller.Company, Vintage1, 10_000m);
        simulation.Ledger.Grant(seller.Company, Vintage2, 10_000m);

        otc.BestBidFor(Vintage1).Should().BeNull("there is no open offer");

        otc.Send(seller, buyer, Vintage1, price: 105m, volume: 10m);
        OtcOffer highest = otc.Send(seller, buyer, Vintage1, price: 112m, volume: 10m);
        otc.Send(seller, buyer, Vintage1, price: 108m, volume: 10m);
        otc.Send(seller, buyer, Vintage2, price: 150m, volume: 10m);

        otc.BestBidFor(Vintage1).Should().Be(112m);
        otc.BestBidFor(Vintage2).Should().Be(150m);

        otc.Reject(buyer, highest.Id);

        otc.BestBidFor(Vintage1).Should().Be(108m, "an answered offer is no longer open");
        otc.BestBidFor(Product.Offset).Should().BeNull();
    }

    /// <summary>Clears both lots of an auction on oversubscribed bids; returns vintage 1's price.</summary>
    private static decimal Clear(Auction auction, Unit unit, decimal vintage1Price, decimal vintage2Price)
    {
        auction.PlaceBid(unit, 1, vintage1Price, 500_000m);
        auction.PlaceBid(unit, 2, vintage2Price, 500_000m);

        return auction.Clear().Single(result => result.Vintage == 1).ClearingPrice!.Value;
    }
}
