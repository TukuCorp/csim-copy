using Bunit;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The setup screen's Batch G settings: a sector's intensity target and its growth (audit B12, console
/// #32), a sector's AI distribution and difficulty (console #30), and the exercise's own currency
/// (console #38). Each box starts empty, an empty box leaves the scenario as it was, and whatever is
/// typed reaches the engine's loader through the scenario file the screen writes.
/// </summary>
public sealed class SetupBatchGTests : AdminScreenTestContext
{
    public SetupBatchGTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = ScenarioDraft.Parse(File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json")));
    }

    private ScenarioDraft Draft => Session.Draft!;

    private Simulation Loaded() => ScenarioLoader.LoadJson(Draft.ToJson(), "setup-batch-g");

    [Fact]
    public void Every_new_box_starts_empty_and_the_scenario_loads_as_it_always_did()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-sector-0-intensity").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-sector-0-intensity-growth").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-sector-0-ai-share").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-sector-0-ai-difficulty").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-currency-code").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-currency-symbol").GetAttribute("value").Should().BeEmpty();
        page.Find("#setup-exchange-rate").GetAttribute("value").Should().BeEmpty();

        Simulation loaded = Loaded();
        Simulation shipped = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json"));

        loaded.Rules.Should().BeEquivalentTo(shipped.Rules);
        loaded.Companies.Select(company => company.Owner.Kind).Should().Equal(shipped.Companies.Select(company => company.Owner.Kind));
    }

    [Fact]
    public void A_sectors_intensity_target_and_growth_reach_the_scenario_and_clearing_them_allocates_by_share_again()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-sector-0-intensity").Change("0.022");
        page.Find("#setup-sector-0-intensity-growth").Change("-3");

        Simulation loaded = Loaded();

        loaded.Sectors[0].CarbonIntensityTarget.Should().Be(0.022m);
        loaded.Sectors[0].CarbonIntensityGrowth.Should().Be(-0.03m);
        loaded.Sectors[1].CarbonIntensityTarget.Should().BeNull();
        page.Find("#setup-sector-0-intensity-today").TextContent.Should().Contain("0.025", "the shipped sector emits 0.025 t per unit of normal profit today");

        page.Find("#setup-sector-0-intensity").Change(string.Empty);
        page.Find("#setup-sector-0-intensity-growth").Change(string.Empty);

        Draft.Sectors[0].CarbonIntensityTarget.Should().BeNull();
        Draft.Sectors[0].CarbonIntensityGrowth.Should().BeNull();
    }

    [Fact]
    public void A_sectors_ai_share_hands_its_last_companies_to_the_bots_on_the_screen_and_in_the_run()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();
        string power = Draft.Sectors[0].Name!;
        int[] powerRows = [.. Enumerable.Range(0, Draft.Companies.Count).Where(index => Draft.Companies[index].Sector == power)];

        page.Find("#setup-sector-0-ai-share").Change("50");
        page.Find("#setup-sector-0-ai-difficulty").Change("Hard");

        Simulation loaded = Loaded();
        int bots = (int)Math.Round(powerRows.Length * 0.5m, MidpointRounding.AwayFromZero);

        loaded.Sectors[0].AiShare.Should().Be(0.5m);
        loaded.Sectors[0].AiDifficulty.Should().Be(BotDifficulty.Hard);
        loaded.Companies.Select(company => company.Owner.Kind == PlayerKind.Ai ? "ai" : "human")
            .Should().Equal(Draft.Companies.Select(company => company.OwnerKind), "the owners on the screen are the owners the run gets");
        page.Find($"#setup-sector-0-ai-count").TextContent.Should().Contain(bots.ToString(System.Globalization.CultureInfo.CurrentCulture))
            .And.Contain(powerRows.Length.ToString(System.Globalization.CultureInfo.CurrentCulture));
        page.Find($"#setup-company-{powerRows[0]}-owner").HasAttribute("disabled").Should().BeTrue("the share decides who runs a company in that sector");

        page.Find("#setup-sector-0-ai-share").Change(string.Empty);
        page.Find("#setup-sector-0-ai-difficulty").Change(string.Empty);

        Draft.Sectors[0].AiShare.Should().BeNull();
        Draft.Sectors[0].AiDifficulty.Should().BeNull();
        page.Find($"#setup-company-{powerRows[0]}-owner").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void A_scenario_that_arrives_with_an_ai_share_shows_the_owners_the_run_will_get()
    {
        string json = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));
        int sectors = json.IndexOf("\"emissionShare\":", StringComparison.Ordinal);
        Session.Draft = ScenarioDraft.Parse(json.Insert(sectors, "\"aiShare\": 0.25, "));

        RenderComponent<AdminSetup>();

        Loaded().Companies.Select(company => company.Owner.Kind == PlayerKind.Ai ? "ai" : "human")
            .Should().Equal(Draft.Companies.Select(company => company.OwnerKind));
    }

    [Fact]
    public void The_exercises_currency_code_symbol_and_rate_reach_the_scenario()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-currency-code").Change("vnd");
        page.Find("#setup-currency-symbol").Change("₫");
        page.Find("#setup-exchange-rate").Change("25000");

        Parameters rules = Loaded().Rules;

        rules.CurrencyCode.Should().Be("VND");
        rules.CurrencySymbol.Should().Be("₫");
        rules.ExchangeRate.Should().Be(25_000m);

        page.Find("#setup-currency-code").Change(string.Empty);
        page.Find("#setup-currency-symbol").Change(string.Empty);
        page.Find("#setup-exchange-rate").Change(string.Empty);

        Draft.Parameters.CurrencyCode.Should().BeNull("an empty code leaves the currency to the host");
        Draft.Parameters.CurrencySymbol.Should().BeNull();
        Draft.Parameters.ExchangeRate.Should().BeNull();
    }
}
