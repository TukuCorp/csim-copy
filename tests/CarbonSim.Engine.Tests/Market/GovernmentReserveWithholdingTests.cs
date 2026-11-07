using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// The administrator's "amount of allowances withheld" (catalog `GovernmentReservePercent`): a share of
/// each year's auctionable volume kept out of the schedule and left in the government's reserve. The
/// existing re-offer share (`GovernmentReserveToAuctionPercent`) then decides whether any of it comes
/// back at the next auction.
/// </summary>
public sealed class GovernmentReserveWithholdingTests
{
    private static decimal ScheduledForYear(AuctionSchedule schedule, int year) =>
        schedule.Auctions.Where(auction => auction.Year == year)
            .SelectMany(auction => auction.Lots)
            .Where(lot => lot.Vintage == year)
            .Sum(lot => lot.Volume);

    private static Simulation Build(decimal withheld, decimal reoffer = 0m) => TestSimulation.Build(
        rules: parameters => parameters with
        {
            GovernmentReservePercent = withheld,
            GovernmentReserveToAuctionPercent = reoffer,
        });

    [Fact]
    public void With_nothing_withheld_every_auctionable_tonne_is_scheduled()
    {
        Simulation simulation = Build(0m);
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);
        decimal auctionable = simulation.Allocation.AuctionableVolumeForYear(1);

        ScheduledForYear(schedule, 1).Should().Be(auctionable);
        simulation.Government.Held(1).Should().Be(0m, "the whole year's volume went into the auctions");
    }

    [Fact]
    public void A_share_of_the_year_is_held_back_and_stays_in_the_reserve()
    {
        Simulation simulation = Build(0.25m);
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);
        decimal auctionable = simulation.Allocation.AuctionableVolumeForYear(1);

        ScheduledForYear(schedule, 1).Should().Be(auctionable * 0.75m);
        simulation.Government.Held(1).Should().Be(auctionable * 0.25m);
    }

    [Fact]
    public void The_withholding_applies_to_every_year_of_the_run()
    {
        Simulation simulation = Build(0.10m);
        AuctionSchedule schedule = AuctionSchedule.Build(simulation);

        for (int year = 1; year <= 3; year++)
        {
            decimal auctionable = simulation.Allocation.AuctionableVolumeForYear(year);
            ScheduledForYear(schedule, year).Should().Be(auctionable - Math.Round(auctionable * 0.10m, 0, MidpointRounding.AwayFromZero));
        }
    }

    [Fact]
    public void The_reoffer_share_can_still_bring_the_reserve_back_at_the_next_auction()
    {
        Simulation none = Build(0.25m);
        Simulation half = Build(0.25m, reoffer: 0.5m);
        AuctionSchedule withoutReoffer = AuctionSchedule.Build(none);
        AuctionSchedule withReoffer = AuctionSchedule.Build(half);

        withoutReoffer.ForSection(1, 4).Clear();
        withReoffer.ForSection(1, 4).Clear();

        decimal without = withoutReoffer.ForSection(2, 1).Lots.Where(lot => lot.Vintage == 1).Sum(lot => lot.Volume);
        decimal with = withReoffer.ForSection(2, 1).Lots.Where(lot => lot.Vintage == 1).Sum(lot => lot.Volume);

        with.Should().BeGreaterThan(without, "half the reserve came back into the next auction");
    }

    [Fact]
    public void The_system_report_carries_the_withheld_volume_for_the_year_and_to_date()
    {
        Simulation simulation = Build(0.10m);
        AuctionSchedule.Build(simulation);

        SystemReport report = SystemReport.For(simulation, 2);

        report.ReserveWithheldThisYear.Should().Be(
            Math.Round(simulation.Allocation.AuctionableVolumeForYear(2) * 0.10m, 0, MidpointRounding.AwayFromZero));
        report.ReserveWithheldToDate.Should().Be(
            Math.Round(simulation.Allocation.AuctionableVolumeForYear(1) * 0.10m, 0, MidpointRounding.AwayFromZero)
            + Math.Round(simulation.Allocation.AuctionableVolumeForYear(2) * 0.10m, 0, MidpointRounding.AwayFromZero));
    }
}
