using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Clock;

/// <summary>
/// The trainer's "Set Simulation Clock" (catalog `SetSimulationClock`): a stopped clock may be moved
/// to another point of the live year. Moving it on past an auction window closes that auction the
/// next time the clock runs; it may not be moved back over an auction that has already cleared, and a
/// year that is over, or a clock that is running, is not moved at all (lesson 2).
/// </summary>
public sealed class SetClockTests
{
    // Twenty-minute year, four auctions: each section is five minutes, each window three.
    private static (SimulationRun Run, TestTimeProvider Time) Paused()
    {
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(TestSimulation.Build(), time);
        run.Start();
        run.Pause();

        return (run, time);
    }

    [Fact]
    public void A_paused_clock_moves_to_the_date_set_and_stays_paused()
    {
        (SimulationRun run, _) = Paused();

        run.SetClock(TimeSpan.FromMinutes(11));

        run.Clock.ElapsedInYear.Should().Be(TimeSpan.FromMinutes(11));
        run.Clock.CurrentAuction.Should().Be(3);
        run.Clock.State.Should().Be(SimulationState.Paused);
    }

    [Fact]
    public void The_auctions_the_clock_was_moved_past_close_when_it_runs_again()
    {
        (SimulationRun run, _) = Paused();

        run.SetClock(TimeSpan.FromMinutes(11));
        run.Resume();
        run.Advance();

        run.Auctions.ForSection(1, 1).IsCleared.Should().BeTrue();
        run.Auctions.ForSection(1, 2).IsCleared.Should().BeTrue();
        run.Auctions.ForSection(1, 3).IsCleared.Should().BeFalse();
        run.Clock.IsAuctionOpen.Should().BeTrue("eleven minutes is inside the third window");
    }

    [Fact]
    public void A_clock_may_not_go_back_over_an_auction_that_has_cleared()
    {
        (SimulationRun run, TestTimeProvider time) = Paused();
        run.Resume();
        time.Advance(TimeSpan.FromMinutes(4));
        run.Advance();
        run.Pause();

        Action back = () => run.SetClock(TimeSpan.FromMinutes(1));

        back.Should().Throw<InvalidOperationException>();
        run.Clock.ElapsedInYear.Should().Be(TimeSpan.FromMinutes(4));
    }

    [Fact]
    public void A_running_clock_is_not_moved()
    {
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(TestSimulation.Build(), time);
        run.Start();

        Action set = () => run.SetClock(TimeSpan.FromMinutes(6));

        set.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_time_outside_the_year_is_refused()
    {
        (SimulationRun run, _) = Paused();

        Action late = () => run.SetClock(TimeSpan.FromMinutes(20));
        Action early = () => run.SetClock(TimeSpan.FromMinutes(-1));

        late.Should().Throw<ArgumentOutOfRangeException>();
        early.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_year_that_is_over_is_not_moved()
    {
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(TestSimulation.Build(), time);
        run.Start();
        time.Advance(TimeSpan.FromMinutes(21));
        run.Advance();

        run.Clock.State.Should().Be(SimulationState.TradingHalted);
        Action set = () => run.SetClock(TimeSpan.FromMinutes(19));

        set.Should().Throw<InvalidOperationException>();
    }
}
