using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Forms;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The console setup's roster and setup data (Batch C2): companies and units added, deleted and moved
/// to another sector with a human or AI owner (catalog `AddCompany`, `AddUnit`, `DeleteUnit`,
/// `AssignSector`), a unit's own abatement configuration (`UnitAbatementConfigurationFor_X`,
/// `MaximumQuantityOfAbatement`, `AllowReimplement`), and the setup downloaded and uploaded as a
/// scenario file (`Download`, `Upload`).
/// </summary>
public sealed class SetupRosterTests : AdminScreenTestContext
{
    public SetupRosterTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters { Years = 3 },
            Sectors = [new DraftSector { Name = "Power", EmissionShare = 0.6m }, new DraftSector { Name = "Cement", EmissionShare = 0.4m }],
            Companies =
            [
                new DraftCompany
                {
                    Name = "Delta Power",
                    Sector = "Power",
                    OwnerKind = "human",
                    Capital = 1_000_000m,
                    OverdraftLimit = 0m,
                    Units = [new DraftUnit { Name = "Delta 1", BaselineEmissions = 100_000m }, new DraftUnit { Name = "Delta 2", BaselineEmissions = 50_000m }],
                },
            ],
        };
    }

    private ScenarioDraft Draft => Session.Draft!;

    [Fact]
    public void A_company_is_added_moved_to_another_sector_given_to_the_ai_and_deleted()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-new-company-name").Change("Song Da Cement");
        page.Find("#setup-add-company").Click();

        DraftCompany added = Draft.Companies.Should().HaveCount(2).And.Subject.Last();
        added.Name.Should().Be("Song Da Cement");
        added.Sector.Should().Be("Power", "a new company starts in the first sector");
        added.OwnerKind.Should().Be("human");
        added.Capital.Should().Be(1_000_000m, "it starts with the first company's finances");

        page.Find("#setup-company-1-sector").Change("Cement");
        page.Find("#setup-company-1-owner").Change("ai");

        added.Sector.Should().Be("Cement");
        added.OwnerKind.Should().Be("ai");

        page.Find("#setup-company-0-delete").Click();

        Draft.Companies.Should().ContainSingle().Which.Should().BeSameAs(added);
    }

    [Fact]
    public void A_unit_is_added_to_a_company_edited_and_deleted()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-new-unit-name").Change("Delta 3");
        page.Find("#setup-add-unit").Click();

        List<DraftUnit> units = Draft.Companies[0].Units;
        units.Select(unit => unit.Name).Should().Equal("Delta 1", "Delta 2", "Delta 3");

        page.Find("#setup-unit-0-2-baseline").Change("75000");
        page.Find("#setup-unit-0-2-profit").Change("3000000");
        page.Find("#setup-unit-0-0-delete").Click();

        units.Select(unit => unit.Name).Should().Equal("Delta 2", "Delta 3");
        units[1].BaselineEmissions.Should().Be(75_000m);
        units[1].NormalOperatingProfit.Should().Be(3_000_000m);
    }

    [Fact]
    public void A_units_own_abatement_its_maximum_share_and_reimplement_are_set()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-unit-0-1-max-abatement").Change("40");
        page.Find("#setup-unit-0-1-reimplement").Change(true);
        page.Find("#setup-unit-0-1-abatement").Click();
        page.Find("#setup-unit-0-1-add-option").Click();
        page.Find("#setup-unit-0-1-abatement-0-code").Change("U1");
        page.Find("#setup-unit-0-1-abatement-0-reduction").Change("0.1");

        DraftUnit unit = Draft.Companies[0].Units[1];
        unit.MaximumAbatementShare.Should().Be(0.4m);
        unit.AllowReimplement.Should().BeTrue();
        unit.AbatementOptions.Should().ContainSingle().Which.Code.Should().Be("U1");
        unit.AbatementOptions![0].AnnualReductionShare.Should().Be(0.1m);
        Draft.Companies[0].Units[0].AbatementOptions.Should().BeNull("the other unit keeps to its sector menu");

        page.Find("#setup-unit-0-1-max-abatement").Change(string.Empty);

        unit.MaximumAbatementShare.Should().BeNull("an empty box lets the unit abate all it emits");
    }

    [Fact]
    public void The_setup_downloads_as_a_scenario_file_that_loads_back_to_the_same_draft()
    {
        string shipped = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));
        Session.Draft = ScenarioDraft.Parse(shipped);
        Session.Draft.Companies[0].Units[0].MaximumAbatementShare = 0.5m;
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-download").Click();

        JSRuntimeInvocation download = JSInterop.Invocations["carbonsimDownload"].Should().ContainSingle().Subject;
        download.Arguments[0].Should().Be("scenario.json");
        string json = download.Arguments[1].Should().BeOfType<string>().Subject;

        // Nothing the scenario file says is lost on the way out: the download builds the run the
        // shipped file builds, but for the one setting changed on the screen.
        Simulation loaded = ScenarioLoader.LoadJson(json, "downloaded");
        Simulation original = ScenarioLoader.LoadJson(shipped, "shipped");
        loaded.Rules.Should().BeEquivalentTo(original.Rules);
        loaded.Sectors.Select(Describe).Should().Equal(original.Sectors.Select(Describe));
        loaded.Units.Skip(1).Select(Describe).Should().Equal(original.Units.Skip(1).Select(Describe));
        loaded.Units[0].MaximumAbatementShare.Should().Be(0.5m);
        ScenarioDraft.Parse(json).ToJson().Should().Be(Draft.ToJson(), "the file loads back to the same draft");
    }

    private static string Describe(Sector sector) =>
        FormattableString.Invariant($"{sector.Name} {sector.EmissionShare} {sector.FreeAllocationShare} {sector.EmissionVariationRange} {sector.CarbonIntensityTarget} {sector.CarbonIntensityGrowth} {sector.AiShare} {sector.AiDifficulty} {string.Join(",", sector.AbatementMenu.Select(menu => FormattableString.Invariant($"{menu.Code}:{menu.AnnualReductionShare}:{menu.UpfrontCostPerTonne}:{menu.AnnualNetRevenuePerTonne}:{menu.ImplementationYears}:{menu.LifetimeYears}")))}");

    private static string Describe(Unit unit) =>
        FormattableString.Invariant($"{unit.Name} {unit.Company.Name} {unit.Company.Owner.Kind} {unit.Company.Capital} {unit.Company.OverdraftLimit} {unit.BaselineEmissions} {unit.NormalOperatingProfit} {unit.AllocationFactor} {unit.OffsetSupplyShare} {unit.MaximumAbatementShare} {unit.AllowReimplement} {string.Join(",", unit.AbatementOptions.Select(option => FormattableString.Invariant($"{option.Code}:{option.UpfrontCost}:{option.AnnualReduction}:{option.AnnualNetRevenue}")))}");

    [Fact]
    public void An_uploaded_scenario_fills_the_setup_and_one_that_does_not_load_is_refused_with_its_errors()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();
        string shipped = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText("{ \"name\": \"Broken\" }", "broken.json"));

        page.Find(".notice-error").TextContent.Should().Contain("parameters");
        page.Find("#setup-name").GetAttribute("value").Should().Be("Draft run", "a file that does not load leaves the setup as it was");

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(shipped, "vietnam-2024.json"));

        page.FindAll(".notice-error").Should().BeEmpty();
        page.Find("#setup-name").GetAttribute("value").Should().Be(ScenarioDraft.Parse(shipped).Name);
        page.FindAll("#setup-company-0-name").Should().ContainSingle();
    }
}
