using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Console setup for Batch G: an intensity benchmark per sector with per-unit outputs (B12),
/// the AI share and difficulty per sector (admin #30), and a currency per exercise (admin #38).
/// </summary>
public sealed class SetupBatchGTests : AdminScreenTestContext
{
    public SetupBatchGTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters { Years = 3 },
            Sectors = [new DraftSector { Name = "Power", EmissionShare = 1m }],
            Companies =
            [
                new DraftCompany
                {
                    Name = "Delta Power",
                    Sector = "Power",
                    OwnerKind = "human",
                    Capital = 1_000_000m,
                    OverdraftLimit = 0m,
                    Units = [new DraftUnit { Name = "Delta 1", BaselineEmissions = 100_000m }],
                },
                new DraftCompany
                {
                    Name = "Red River Power",
                    Sector = "Power",
                    OwnerKind = "human",
                    Capital = 1_000_000m,
                    OverdraftLimit = 0m,
                    Units = [new DraftUnit { Name = "Red 1", BaselineEmissions = 100_000m }],
                },
            ],
        };
    }

    private ScenarioDraft Draft => Session.Draft!;

    [Fact]
    public void A_sector_benchmark_and_unit_outputs_are_set()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-sector-0-benchmark").Change("0.5");
        page.Find("#setup-unit-0-0-output").Change("200000");

        Draft.Sectors[0].IntensityBenchmark.Should().Be(0.5m);
        Draft.Companies[0].Units[0].AnnualOutput.Should().Be(200_000m);
    }

    [Fact]
    public void The_ai_share_applies_to_the_draft_deterministically()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-sector-0-ai-share").Change("50");
        page.Find("#setup-sector-0-apply-ai").Click();

        Draft.Companies[0].OwnerKind.Should().Be("ai", "the first company in draft order goes to the bots first");
        Draft.Companies[1].OwnerKind.Should().Be("human");
        Draft.Sectors[0].AiShare.Should().Be(0.5m);
    }

    [Fact]
    public void A_scenario_that_arrives_with_an_ai_share_shows_the_owners_the_run_will_get()
    {
        Draft.Sectors[0].AiShare = 0.5m;

        RenderComponent<AdminSetup>();

        Draft.Companies[0].OwnerKind.Should().Be("ai", "the first company in draft order goes to the bots first");
        Draft.Companies[1].OwnerKind.Should().Be("human");
    }

    [Fact]
    public void The_sector_difficulty_sticks_to_the_draft()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-sector-0-ai-difficulty").Change("Easy");

        Draft.Sectors[0].AiDifficulty.Should().Be("Easy");
    }

    [Fact]
    public void A_currency_per_exercise_is_set()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-currency-code").Change("EUR");
        page.Find("#setup-currency-symbol").Change("\u20AC");

        Draft.Parameters.CurrencyCode.Should().Be("EUR");
        Draft.Parameters.CurrencySymbol.Should().Be("\u20AC");
    }
}
