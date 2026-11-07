using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Bots;

/// <summary>
/// AI distribution within a sector (admin #30): a sector may name its own difficulty, and the
/// bots of its companies play at it instead of the exercise-wide difficulty. Absent, the fleet
/// plays at the exercise difficulty as before.
/// </summary>
public sealed class SectorDifficultyTests
{
    [Fact]
    public void A_sector_difficulty_overrides_the_fleet_difficulty_for_its_companies()
    {
        Simulation simulation = TestSimulation.Build(
            rules: parameters => parameters with { AiDifficulty = BotDifficulty.Hard },
            powerAiDifficulty: BotDifficulty.Easy);

        SimulationBots bots = SimulationBots.Create(simulation);
        ComplianceBot powerBot = bots.Bots.Should().ContainSingle(
            bot => bot.Company.Id == 3).Subject;

        powerBot.Settings.Difficulty.Should().Be(BotDifficulty.Easy);
    }

    [Fact]
    public void Sectors_without_a_difficulty_play_at_the_fleet_difficulty()
    {
        Simulation simulation = TestSimulation.Build(
            rules: parameters => parameters with { AiDifficulty = BotDifficulty.Hard });

        SimulationBots bots = SimulationBots.Create(simulation);

        bots.Bots.Should().ContainSingle().Which.Settings.Difficulty.Should().Be(BotDifficulty.Hard);
    }

    [Fact]
    public void A_refreshed_bot_keeps_its_settings_but_a_new_bot_takes_its_sector_difficulty()
    {
        Simulation simulation = TestSimulation.Build(powerAiDifficulty: BotDifficulty.Easy);
        SimulationBots fleet = SimulationBots.Create(simulation);

        // The trainer hands the human cement unit to a bot: the new bot plays at the cement
        // sector difficulty, while the existing power bot is untouched.
        TestSimulation.Unit(simulation, 4).AutoTrade = true;
        SimulationBots refreshed = SimulationBots.Refresh(simulation, fleet);

        refreshed.Bots.Should().HaveCount(2);
        refreshed.Bots.Single(bot => bot.Company.Id == 3).Settings.Difficulty.Should().Be(BotDifficulty.Easy);
        refreshed.Bots.Single(bot => bot.Company.Id == 2).Settings.Difficulty.Should().Be(BotDifficulty.Normal);
    }
}
