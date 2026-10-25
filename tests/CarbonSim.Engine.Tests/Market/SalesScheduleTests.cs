using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// The schedule of sales by vintage (audit E10; catalog `ScheduleOfSalesByVintage`,
/// `percent_OfFutureVintage`): a year's auctions may sell slices of several later vintages, not only
/// the next one. Without a schedule the one forward share is the whole schedule, exactly as before.
/// </summary>
public sealed class SalesScheduleTests
{
    [Fact]
    public void Without_a_schedule_the_one_forward_share_is_the_schedule()
    {
        Simulation plain = TestSimulation.Build(forwardVintageShare: 0.20m);
        Simulation scheduled = TestSimulation.Build(forwardVintageShare: 0.20m, rules: rules => rules with { ForwardVintageShares = [0.20m] });

        plain.Rules.ForwardSchedule.Should().Equal(0.20m);
        Lots(AuctionSchedule.Build(plain)).Should().BeEquivalentTo(Lots(AuctionSchedule.Build(scheduled)), options => options.WithStrictOrdering());
    }

    [Fact]
    public void A_year_sells_slices_of_two_later_vintages_and_each_vintage_is_sold_once_in_full()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { ForwardVintageShares = [0.20m, 0.10m] });
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);
        decimal Volume(int year) => simulation.Allocation.AuctionableVolumeForYear(year);

        Auction first = schedule.ForSection(1, 1);
        first.Lots.Select(lot => lot.Vintage).Should().Equal(1, 2, 3);
        first.Lots.Skip(1).Should().OnlyContain(lot => lot.IsForward);

        schedule.Auctions.Where(auction => auction.Year == 1).SelectMany(auction => auction.Lots).Where(lot => lot.Vintage == 3)
            .Sum(lot => lot.Volume).Should().Be(Math.Round(0.10m * Volume(3)));
        schedule.Auctions.Where(auction => auction.Year == 2).SelectMany(auction => auction.Lots).Where(lot => lot.Vintage == 3)
            .Sum(lot => lot.Volume).Should().Be(Math.Round(0.20m * Volume(3)));

        foreach (int vintage in simulation.Allocation.Years)
        {
            schedule.Auctions.SelectMany(auction => auction.Lots).Where(lot => lot.Vintage == vintage)
                .Sum(lot => lot.Volume).Should().Be(Volume(vintage));
        }
    }

    [Fact]
    public void A_schedule_may_not_sell_a_vintage_more_than_once()
    {
        (TestSimulation.Parameters() with { ForwardVintageShares = [0.60m, 0.50m] }).Validate()
            .Should().Contain(error => error.Contains("forwardVintageShares", StringComparison.Ordinal));
        (TestSimulation.Parameters() with { ForwardVintageShares = [0.20m, -0.10m] }).Validate()
            .Should().Contain(error => error.Contains("forwardVintageShares", StringComparison.Ordinal));
        (TestSimulation.Parameters() with { ForwardVintageShares = [0.20m, 0.10m] }).Validate().Should().BeEmpty();
    }

    private static AuctionLot[][] Lots(AuctionSchedule schedule) =>
        [.. schedule.Auctions.Select(auction => auction.Lots.ToArray())];
}
