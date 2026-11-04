using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// The optional rules a scenario may name - the penalty multiplier, the market-order variation limit,
/// a free share per year and the emission variation range. Left out, each keeps the run the calibration
/// was measured on; named, the loader reads it, validates it, and a save keeps it.
/// </summary>
public sealed class RuleSettingsTests
{
    private static string Json(string settings) =>
        File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"))
            .Replace("\"forwardVintageShare\":", $"{settings}, \"forwardVintageShare\":", StringComparison.Ordinal);

    [Fact]
    public void A_scenario_that_never_mentions_them_plays_the_rules_it_always_did()
    {
        Parameters rules = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json")).Rules;

        rules.CarbonPenaltyMultiplier.Should().Be(0m);
        rules.MarketOrderVariationLimit.Should().BeNull();
        rules.MarketOrderBand.Should().Be(rules.VolatilityBand);
        rules.FreeAllocationShareByYear.Should().BeEmpty();
        rules.EmissionVariationRange.Should().Be(0m);
        rules.OffsetCarryOverLimit.Should().BeNull("offsets carry over without limit unless the trainer sets one");
        rules.GovernmentReservePercent.Should().Be(0m, "nothing is withheld from the schedule unless the trainer says so");
    }

    [Fact]
    public void A_scenario_names_each_rule_and_a_save_keeps_them()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            Json("\"carbonPenaltyMultiplier\": 3, \"marketOrderVariationLimit\": 0.05, \"freeAllocationShareByYear\": [0.9, 0.85, 0.8], \"emissionVariationRange\": 0.04, \"offsetCarryOverLimit\": 0.05, \"governmentReservePercent\": 0.1"),
            "rule-settings");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Parameters restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation.Rules;

        foreach (Parameters rules in new[] { simulation.Rules, restored })
        {
            rules.CarbonPenaltyMultiplier.Should().Be(3m);
            rules.MarketOrderVariationLimit.Should().Be(0.05m);
            rules.FreeAllocationShareByYear.Should().Equal(0.9m, 0.85m, 0.8m);
            rules.EmissionVariationRange.Should().Be(0.04m);
            rules.OffsetCarryOverLimit.Should().Be(0.05m);
            rules.GovernmentReservePercent.Should().Be(0.1m);
        }
    }

    [Fact]
    public void A_schedule_that_does_not_cover_every_year_is_refused()
    {
        Action load = () => ScenarioLoader.LoadJson(Json("\"freeAllocationShareByYear\": [0.9]"), "short-schedule");

        load.Should().Throw<ScenarioLoadException>().Which.Errors.Should().Contain(error => error.Contains("freeAllocationShareByYear", StringComparison.Ordinal));
    }
}
