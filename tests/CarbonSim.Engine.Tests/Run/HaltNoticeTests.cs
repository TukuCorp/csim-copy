using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Run;

/// <summary>
/// The trainer halt warning reaches the room: a warned halt announces how long is left, the tick
/// that stops trading announces the halt itself, and neither is repeated. The player header strip
/// and the SignalR feed both read these notices, so a dropped one is a room that never hears it.
/// </summary>
public sealed class HaltNoticeTests
{
    private static (SimulationRun Run, TestTimeProvider Time) Started()
    {
        Simulation simulation = TestSimulation.Build();
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(simulation, time);
        run.Start();
        return (run, time);
    }

    [Fact]
    public void A_warned_halt_announces_how_long_the_room_has_left()
    {
        (SimulationRun run, _) = Started();

        RunResult warned = run.RequestHalt(TimeSpan.FromMinutes(2));

        warned.Notices.Should().ContainSingle().Which.Should().Match<RunNotice>(notice =>
            notice.Kind == ClockEventKind.TradingHaltWarned
            && notice.Year == 1
            && notice.TimeLeft == TimeSpan.FromMinutes(2));
    }

    [Fact]
    public void The_tick_that_stops_trading_after_a_warning_announces_the_halt_once()
    {
        (SimulationRun run, TestTimeProvider time) = Started();

        run.RequestHalt(TimeSpan.FromMinutes(2));
        time.Advance(TimeSpan.FromMinutes(2));
        RunResult halted = run.Advance();

        halted.Notices.Should().Contain(notice =>
            notice.Kind == ClockEventKind.TradingHalted && notice.Year == 1);
        run.Advance().Notices.Should().NotContain(notice =>
            notice.Kind == ClockEventKind.TradingHalted || notice.Kind == ClockEventKind.TradingHaltWarned);
    }

    [Fact]
    public void A_halt_without_a_lead_announces_the_halt_at_once()
    {
        (SimulationRun run, _) = Started();

        RunResult halted = run.RequestHalt();

        halted.Notices.Should().ContainSingle().Which.Kind.Should().Be(ClockEventKind.TradingHalted);
    }
}
