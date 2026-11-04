using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// AI distribution within a sector (console #30; catalog `AIDistributionWithinSector`). Assumption: a
/// sector may say what share of its companies the bots run and how sharp those bots are. A share
/// hands the last companies of the sector, in file order, to the bots and the rest to people; a
/// difficulty sets how that sector's bots play. A sector that says neither keeps the owners its
/// companies name and the exercise's difficulty, which is how every exercise played before.
/// </summary>
public sealed class AiDistributionTests
{
    private static readonly string Json = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));

    [Fact]
    public void A_sectors_own_difficulty_sets_how_its_bots_play_and_the_others_keep_the_exercises()
    {
        Simulation simulation = TestSimulation.Build(powerAiDifficulty: BotDifficulty.Easy);

        ComplianceBot aiPower = SimulationBots.Create(simulation).Bots.Single();

        aiPower.Company.Sector.Name.Should().Be("Power");
        aiPower.Settings.Should().Be(BotSettings.For(BotDifficulty.Easy));
    }

    [Fact]
    public void A_unit_switched_to_auto_trade_later_plays_at_its_own_sectors_difficulty()
    {
        Simulation simulation = TestSimulation.Build(cementAiDifficulty: BotDifficulty.Hard);
        SimulationBots fleet = SimulationBots.Create(simulation);

        TestSimulation.Unit(simulation, 4).AutoTrade = true;
        SimulationBots refreshed = SimulationBots.Refresh(simulation, fleet);

        refreshed.Bots.Single(bot => bot.Company.Sector.Name == "Cement").Settings.Difficulty.Should().Be(BotDifficulty.Hard);
        refreshed.Bots.Single(bot => bot.Company.Sector.Name == "Power").Settings.Difficulty.Should().Be(BotDifficulty.Normal);

        TestSimulation.Unit(simulation, 1).AutoTrade = true;
        SimulationBots again = SimulationBots.Refresh(simulation, refreshed);

        again.Bots.Single(bot => bot.Company.Id == 1).Settings.Difficulty
            .Should().Be(BotDifficulty.Normal, "a power unit plays at the exercise's difficulty, not at the first bot's");
    }

    [Fact]
    public void Without_a_sector_difficulty_the_fleet_plays_as_it_always_did()
    {
        Simulation simulation = TestSimulation.Build();

        SimulationBots.Create(simulation, BotSettings.For(BotDifficulty.Hard)).Bots
            .Should().OnlyContain(bot => bot.Settings.Difficulty == BotDifficulty.Hard);
        SimulationBots.Create(simulation).Bots
            .Should().OnlyContain(bot => bot.Settings.Difficulty == BotDifficulty.Normal);
    }

    [Fact]
    public void A_share_hands_the_last_companies_of_the_sector_to_the_bots_and_the_rest_to_people()
    {
        Simulation simulation = ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 0.5, "), "ai-share");
        Company[] power = [.. simulation.Companies.Where(company => company.Sector.Name == "Power")];
        int bots = (int)Math.Round(power.Length * 0.5m, MidpointRounding.AwayFromZero);

        power.Take(power.Length - bots).Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Human);
        power.Skip(power.Length - bots).Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Ai);
        simulation.Sectors[0].AiShare.Should().Be(0.5m);
    }

    [Fact]
    public void A_share_of_none_or_all_makes_every_company_of_the_sector_human_or_ai()
    {
        Simulation none = ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 0, "), "ai-share-none");
        Simulation all = ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 1, "), "ai-share-all");

        none.Companies.Where(company => company.Sector.Name == "Power").Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Human);
        all.Companies.Where(company => company.Sector.Name == "Power").Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Ai);
    }

    [Fact]
    public void Without_a_share_each_company_keeps_the_owner_the_file_names()
    {
        Simulation plain = ScenarioLoader.LoadJson(Json, "ai-share-unset");
        Simulation other = ScenarioLoader.LoadJson(WithFirstSector("\"aiDifficulty\": \"Hard\", "), "ai-share-other");

        other.Companies.Select(company => company.Owner.Kind).Should().Equal(plain.Companies.Select(company => company.Owner.Kind));
        plain.Sectors.Should().OnlyContain(sector => sector.AiShare == null && sector.AiDifficulty == null);
    }

    [Fact]
    public void A_scenario_names_a_sectors_difficulty_a_save_keeps_both_and_bad_values_are_refused()
    {
        Simulation simulation = ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 0.25, \"aiDifficulty\": \"hard\", "), "ai-difficulty-sector");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        simulation.Sectors[0].AiDifficulty.Should().Be(BotDifficulty.Hard);

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        restored.Sectors[0].AiShare.Should().Be(0.25m);
        restored.Sectors[0].AiDifficulty.Should().Be(BotDifficulty.Hard);

        Action share = () => ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 1.5, "), "ai-share-bad");
        Action difficulty = () => ScenarioLoader.LoadJson(WithFirstSector("\"aiDifficulty\": \"impossible\", "), "ai-difficulty-bad");

        share.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("aiShare", StringComparison.Ordinal));
        difficulty.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("aiDifficulty", StringComparison.Ordinal));
    }

    [Fact]
    public void A_sector_refuses_a_share_outside_zero_to_one()
    {
        Action negative = () => _ = new Sector("Power", 0.6m, aiShare: -0.1m);
        Action over = () => _ = new Sector("Power", 0.6m, aiShare: 1.1m);

        negative.Should().Throw<ArgumentOutOfRangeException>();
        over.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static string WithFirstSector(string fields)
    {
        int sectors = Json.IndexOf("\"emissionShare\":", StringComparison.Ordinal);

        return Json.Insert(sectors, fields);
    }
}
