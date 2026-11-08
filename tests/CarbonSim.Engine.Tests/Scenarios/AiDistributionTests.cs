using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// A sector may say what share of its companies the bots run. The loader hands the first
/// companies of the sector, in file order, to the bots and the rest to people, the same
/// direction as the setup screen, rounding to the nearest company. A sector that says
/// nothing keeps the owners its companies name.
/// </summary>
public sealed class AiDistributionTests
{
    private static readonly string Json = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));

    [Fact]
    public void A_share_hands_the_first_companies_of_the_sector_to_the_bots_and_the_rest_to_people()
    {
        Simulation simulation = ScenarioLoader.LoadJson(WithFirstSector("\"aiShare\": 0.5, "), "ai-share");
        Company[] power = [.. simulation.Companies.Where(company => company.Sector.Name == "Power")];
        int bots = (int)Math.Round(power.Length * 0.5m, MidpointRounding.AwayFromZero);

        power.Take(bots).Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Ai);
        power.Skip(bots).Should().OnlyContain(company => company.Owner.Kind == PlayerKind.Human);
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

    private static string WithFirstSector(string fields)
    {
        int sectors = Json.IndexOf("\"emissionShare\":", StringComparison.Ordinal);

        return Json.Insert(sectors, fields);
    }
}
