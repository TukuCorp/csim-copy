using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The console's Add Abatement and Edit Abatement during a run, driven through the host the console
/// calls: a sector's project changes for every unit that has not bought it, and the console sees it.
/// </summary>
public sealed class AbatementConsoleTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public AbatementConsoleTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task The_trainer_adds_a_project_to_a_sector_and_edits_one_mid_run()
    {
        Guid id = Registry().Start(Build(seed: 8301));
        SimulationClockService driver = _host.CreateDriver();
        await driver.StartAsync(id);
        HostedRun run = Registry().Run(id);
        Sector sector = run.Simulation.Units[0].Sector;
        AbatementMenu first = sector.AbatementMenu[0];

        await driver.SetAbatementOptionAsync(id, sector.Name, new AbatementMenu("NEW1", "Added by the trainer", 0.02m, 30m, 0m, 1, 5));
        AbatementMenu dearer = new(first.Code, first.Name, first.AnnualReductionShare, first.UpfrontCostPerTonne * 2m, first.AnnualNetRevenuePerTonne, first.ImplementationYears, first.LifetimeYears);
        await driver.SetAbatementOptionAsync(id, sector.Name, dearer);

        foreach (Unit unit in run.Simulation.Units.Where(unit => ReferenceEquals(unit.Sector, sector)))
        {
            unit.AbatementOptions.Should().Contain(option => option.Code == "NEW1");
            AbatementOption edited = unit.AbatementOptions.Single(option => option.Code == first.Code);

            if (run.Simulation.Abatements.For(unit).All(project => project.Option.Code != first.Code))
            {
                edited.Should().Be(dearer.ForBaseline(unit.BaselineEmissions), "a unit that has not bought it sees the new price");
            }
        }

        sector.AbatementMenu.Select(menu => menu.Code).Should().Contain("NEW1");
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    private static Simulation Build(int seed) => ScenarioLoader.LoadJson(
        TestRunFactory.ScenarioJson.Replace("\"seed\": 7", $"\"seed\": {seed}", StringComparison.Ordinal),
        "abatement-console");
}
