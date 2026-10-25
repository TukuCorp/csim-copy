using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// The console setup's settings a scenario may name: the linear cap path, the schedule of sales by
/// vintage, the automatic-banking and unlimited-budget switches, and a sector's own emission variation
/// range. Left out, each keeps the calibrated run; named, the loader reads it and a save keeps it.
/// </summary>
public sealed class SetupSettingsTests
{
    private static string Json(string settings, string sector = "") =>
        File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"))
            .Replace("\"forwardVintageShare\":", settings.Length > 0 ? $"{settings}, \"forwardVintageShare\":" : "\"forwardVintageShare\":", StringComparison.Ordinal)
            .Replace("\"emissionShare\": 0.43,", $"{sector} \"emissionShare\": 0.43,", StringComparison.Ordinal);

    [Fact]
    public void A_scenario_that_never_mentions_them_plays_the_run_it_always_did()
    {
        Simulation simulation = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json"));

        simulation.Rules.LinearCapReduction.Should().BeFalse();
        simulation.Rules.ForwardVintageShares.Should().BeEmpty();
        simulation.Rules.AutomaticBanking.Should().BeTrue();
        simulation.Rules.UnlimitedBudget.Should().BeFalse();
        simulation.Sectors.Should().OnlyContain(sector => sector.EmissionVariationRange == null);
    }

    [Fact]
    public void A_scenario_names_each_setting_and_a_save_keeps_them()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            Json(
                "\"linearCapReduction\": true, \"forwardVintageShares\": [0.2, 0.1], \"automaticBanking\": false, \"unlimitedBudget\": true",
                "\"emissionVariationRange\": 0.05,"),
            "setup-settings");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        foreach (Simulation loaded in new[] { simulation, restored })
        {
            loaded.Rules.LinearCapReduction.Should().BeTrue();
            loaded.Rules.ForwardVintageShares.Should().Equal(0.2m, 0.1m);
            loaded.Rules.AutomaticBanking.Should().BeFalse();
            loaded.Rules.UnlimitedBudget.Should().BeTrue();
            loaded.Sectors.Single(sector => sector.Name == "Power").EmissionVariationRange.Should().Be(0.05m);
        }
    }

    [Fact]
    public void A_sector_range_outside_0_to_1_is_refused()
    {
        Action load = () => ScenarioLoader.LoadJson(Json(string.Empty, "\"emissionVariationRange\": 1.5,"), "bad-sector-range");

        load.Should().Throw<ScenarioLoadException>().Which.Errors.Should().Contain(error => error.Contains("emissionVariationRange", StringComparison.Ordinal));
    }
}
