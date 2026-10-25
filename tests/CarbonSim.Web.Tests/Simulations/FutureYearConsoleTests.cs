using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The console's year-end modifications for the years not yet granted, and the trainer setting the
/// simulation clock, driven through the host the console calls.
/// </summary>
public sealed class FutureYearConsoleTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public FutureYearConsoleTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task The_trainer_changes_the_later_years_and_the_room_is_told()
    {
        Guid id = Registry().Start(Build(seed: 8201));
        SimulationClockService driver = _host.CreateDriver();
        await driver.StartAsync(id);

        await driver.ChangeFutureYearsAsync(id, new FutureYearChange { Cap = 800_000m, FreeAllocationShare = 0.5m });

        HostedRun run = Registry().Run(id);
        run.Simulation.Allocation.CapForYear(2).Should().Be(800_000m);
        run.Simulation.Rules.FreeAllocationShareFor(2).Should().Be(0.5m);
        run.Chat.Should().ContainSingle(line => line.From == "Administrator" && line.To == null);
    }

    [Fact]
    public async Task A_paused_clock_is_set_and_a_running_one_is_refused()
    {
        Guid id = Registry().Start(Build(seed: 8202));
        SimulationClockService driver = _host.CreateDriver();
        await driver.StartAsync(id);

        Func<Task> running = () => driver.SetClockAsync(id, TimeSpan.FromMinutes(5));
        await running.Should().ThrowAsync<InvalidOperationException>();

        await driver.PauseAsync(id);
        await driver.SetClockAsync(id, TimeSpan.FromMinutes(5));

        HostedRun run = Registry().Run(id);
        run.Clock.ElapsedInYear.Should().Be(TimeSpan.FromMinutes(5));
        run.Clock.State.Should().Be(SimulationState.Paused);
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    private static Simulation Build(int seed) => ScenarioLoader.LoadJson(
        TestRunFactory.ScenarioJson.Replace("\"seed\": 7", $"\"seed\": {seed}", StringComparison.Ordinal),
        "future-years");
}
