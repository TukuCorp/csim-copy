using System.Collections.Concurrent;
using CarbonSim.Engine.Domain;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The trainer halt warning reaches the watchers over the hub: a warned halt pushes how long is
/// left, and the tick that stops trading pushes the halt itself. The player header strip counts
/// down from the same notices, so this is the push half of player row 34 and console row 3.
/// </summary>
public sealed class HaltBroadcastTests : IClassFixture<SimulationTestHost>, IAsyncLifetime
{
    private readonly SimulationTestHost _host;
    private readonly ConcurrentQueue<HubEvent> _seen = new();
    private HubConnection? _connection;
    private SignedIn _delta = null!;
    private Guid _simulationId;

    public HaltBroadcastTests(SimulationTestHost host)
    {
        _host = host;
    }

    public async Task InitializeAsync()
    {
        Simulation simulation = TestRunFactory.Build();
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        _simulationId = runs.Start(simulation);
        _delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        _connection = _host.CreateHubBuilder(_delta.Cookie).Build();
        _connection.On<int, TimeSpan>(
            "TradingHaltWarned",
            (year, left) => _seen.Enqueue(new HubEvent("TradingHaltWarned", [year, left])));
        _connection.On<int, int>(
            "TradingHalted",
            (year, auction) => _seen.Enqueue(new HubEvent("TradingHalted", [year, auction])));
        await _connection.StartAsync();
        await _connection.InvokeAsync("JoinSimulation", _simulationId);
    }

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task A_warned_halt_pushes_the_countdown_then_the_halt()
    {
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        SimulationClockService driver = _host.CreateDriver();
        await driver.StartAsync(_simulationId);
        runs.Run(_simulationId).Clock.IsAuctionOpen.Should().BeTrue();

        await driver.RequestHaltAsync(_simulationId, TimeSpan.FromMinutes(2));

        for (int attempt = 0; attempt < 50 && !_seen.Any(@event => @event.Method == "TradingHaltWarned"); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        HubEvent warned = _seen.Should().ContainSingle(@event => @event.Method == "TradingHaltWarned").Subject;
        Convert.ToInt32(warned.Args[0], System.Globalization.CultureInfo.InvariantCulture).Should().Be(1);
        ((TimeSpan)warned.Args[1]!).Should().Be(TimeSpan.FromMinutes(2));

        _host.FakeTime.Advance(TimeSpan.FromMinutes(2));
        await driver.TickAsync(_simulationId);

        for (int attempt = 0; attempt < 50 && !_seen.Any(@event => @event.Method == "TradingHalted"); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        HubEvent halted = _seen.Should().ContainSingle(@event => @event.Method == "TradingHalted").Subject;
        Convert.ToInt32(halted.Args[0], System.Globalization.CultureInfo.InvariantCulture).Should().Be(1);
    }

    private sealed record HubEvent(string Method, object?[] Args);
}
