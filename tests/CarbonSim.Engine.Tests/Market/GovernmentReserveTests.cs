using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// The government reserve withheld from the schedule (audit E12; catalog `GovernmentReservePercent`):
/// a share of each vintage the government keeps back when the auctions are laid out. Zero, the default,
/// schedules the whole auctionable volume as before. What is withheld stays in the reserve, where the
/// reserve-to-auction share can offer it again.
/// </summary>
public sealed class GovernmentReserveTests
{
    private const decimal YearOneAuctionable = 950_000m;

    [Fact]
    public void By_default_the_whole_auctionable_volume_is_scheduled()
    {
        Simulation simulation = TestSimulation.Build();
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);

        simulation.Government.Held(1).Should().Be(0m);
        OfferedOf(schedule, 1).Should().Be(YearOneAuctionable);
    }

    [Fact]
    public void A_reserve_share_keeps_that_much_of_every_vintage_out_of_the_auctions()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { GovernmentReservePercent = 0.10m });
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);

        simulation.Government.Held(1).Should().Be(95_000m);
        schedule.ForSection(1, 1).Lots.Should().ContainSingle().Which.Volume.Should().Be(213_750m, "a quarter of the 855,000 t scheduled");

        foreach (int vintage in simulation.Allocation.Years)
        {
            decimal issued = simulation.Government.Issued(vintage);
            decimal withheld = Math.Round(issued * 0.10m, 0, MidpointRounding.AwayFromZero);

            simulation.Government.Held(vintage).Should().Be(withheld);
            OfferedOf(schedule, vintage).Should().Be(issued - withheld, "every tonne is either scheduled or withheld");
        }
    }

    [Fact]
    public void Withheld_volume_stays_back_even_when_demand_would_take_it_and_is_offered_again_from_the_reserve()
    {
        Simulation simulation = TestSimulation.Build(
            governmentReserveToAuctionPercent: 1m,
            rules: rules => rules with { GovernmentReservePercent = 0.10m });
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);

        // Every year-1 auction is bid out: unit 1 asks for more than any lot holds.
        decimal sold = 0m;

        foreach (int sequence in new[] { 1, 2, 3, 4 })
        {
            Auction auction = schedule.ForSection(1, sequence);
            auction.PlaceBid(simulation.FindUnit(1), 1, 120m, 300_000m);
            sold += auction.Clear().Sum(result => result.VolumeSold);
        }

        sold.Should().Be(855_000m, "the 95,000 t withheld were never on offer");
        schedule.ForSection(2, 1).Lots.Where(lot => lot.Vintage == 1).Sum(lot => lot.Volume)
            .Should().Be(95_000m, "the reserve-to-auction share offers the withheld volume in the next year");
        simulation.Government.Held(1).Should().Be(0m);
    }

    [Fact]
    public void A_reserve_share_outside_zero_to_one_is_refused()
    {
        Parameters rules = TestSimulation.Parameters();

        (rules with { GovernmentReservePercent = -0.1m }).Validate().Should().Contain(error => error.Contains("governmentReservePercent", StringComparison.Ordinal));
        (rules with { GovernmentReservePercent = 1.5m }).Validate().Should().Contain(error => error.Contains("governmentReservePercent", StringComparison.Ordinal));
        (rules with { GovernmentReservePercent = 0.2m }).Validate().Should().BeEmpty();
    }

    private static decimal OfferedOf(AuctionSchedule schedule, int vintage) =>
        schedule.Auctions.SelectMany(auction => auction.Lots).Where(lot => lot.Vintage == vintage).Sum(lot => lot.Volume);
}
