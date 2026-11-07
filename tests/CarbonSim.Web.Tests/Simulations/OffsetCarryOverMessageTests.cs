using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// A company that loses offsets at the year end is told so in the room's feed, which is the only
/// place the host reports what reconciliation did (the engine's result carries the figure).
/// </summary>
public sealed class OffsetCarryOverMessageTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public OffsetCarryOverMessageTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task The_year_end_tells_the_room_which_offsets_were_cancelled()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            TestRunFactory.ScenarioJson.Replace(
                "\"forwardVintageShare\": 0,",
                "\"offsetCarryOverLimit\": 5000, \"forwardVintageShare\": 0,",
                StringComparison.Ordinal),
            "carry-over-message");
        Guid id = Registry().Start(simulation);
        SimulationClockService driver = _host.CreateDriver();
        await driver.StartAsync(id);

        Company delta = simulation.Companies.Single(company => company.Name == TestRunFactory.DeltaCompany);
        simulation.Ledger.Grant(delta, Product.Offset, 60_000m);

        _host.FakeTime.Advance(TimeSpan.FromMinutes(25));
        await driver.TickAsync(id);
        await driver.EndYearAsync(id);

        simulation.Compliance.Results.Single(result => result.Company == delta).OffsetsForfeited.Should().Be(45_000m);
        Registry().Run(id).Chat.Should().Contain(line =>
            line.Text.Contains("45,000", StringComparison.Ordinal)
            && line.Text.Contains(TestRunFactory.DeltaCompany, StringComparison.Ordinal));
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();
}
