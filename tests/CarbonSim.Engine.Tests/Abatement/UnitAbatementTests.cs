using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Abatement;

/// <summary>
/// A unit's own abatement configuration (catalog `UnitAbatementConfigurationFor_X`): projects of its
/// own beside its sector's menu, the most of its emissions abatement may remove
/// (`MaximumQuantityOfAbatement`), and whether a project that has run its life may be bought again
/// (`AllowReimplement`). Left out, a unit plays exactly as it did.
/// </summary>
public sealed class UnitAbatementTests
{
    private const string FirstUnit = "\"name\": \"Công ty Điện lực Bình Minh\",\n          \"baselineEmissions\": 2550258,";

    private static string Json(string unitSettings) =>
        File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"))
            .ReplaceLineEndings("\n")
            .Replace(FirstUnit, $"{FirstUnit} {unitSettings}", StringComparison.Ordinal);

    [Fact]
    public void A_scenario_that_never_mentions_them_keeps_every_unit_on_its_sector_menu_without_limits()
    {
        Simulation simulation = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json"));

        simulation.Units.Should().OnlyContain(unit => unit.MaximumAbatementShare == 1m && !unit.AllowReimplement);
        simulation.Units.Should().OnlyContain(unit => unit.AbatementOptions.Count == unit.Sector.AbatementMenu.Count);
    }

    [Fact]
    public void A_unit_of_its_own_adds_projects_to_its_sector_menu_and_a_save_keeps_its_settings()
    {
        string json = Json(
            "\"maximumAbatementShare\": 0.3, \"allowReimplement\": true, \"abatementOptions\": [{ \"code\": \"U1\", \"name\": \"Own boiler\", \"annualReductionShare\": 0.1, \"upfrontCostPerTonne\": 50, \"annualNetRevenuePerTonne\": 0, \"implementationYears\": 1, \"lifetimeYears\": 5 }],");
        json.Should().Contain("\"U1\"", "the test must reach the first unit");
        Simulation simulation = ScenarioLoader.LoadJson(json, "unit-abatement");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        foreach (Simulation loaded in new[] { simulation, restored })
        {
            Unit unit = loaded.Units[0];
            unit.MaximumAbatementShare.Should().Be(0.3m);
            unit.AllowReimplement.Should().BeTrue();
            unit.AbatementOptions.Should().HaveCount(unit.Sector.AbatementMenu.Count + 1);
            AbatementOption own = unit.AbatementOptions[^1];
            own.Code.Should().Be("U1");
            own.AnnualReduction.Should().Be(255_025.8m, "a tenth of the unit's baseline");
            own.UpfrontCost.Should().Be(12_751_290m);
            loaded.Units[1].AbatementOptions.Should().NotContain(option => option.Code == "U1", "the project is the first unit's own");
        }
    }

    [Fact]
    public void A_unit_project_that_reuses_a_sector_code_or_a_share_outside_0_to_1_is_refused()
    {
        string code = ScenarioLoader.LoadFile(Path.Combine("scenarios", "vietnam-2024.json")).Units[0].AbatementOptions[0].Code;

        Action clash = () => ScenarioLoader.LoadJson(
            Json($"\"abatementOptions\": [{{ \"code\": \"{code}\", \"name\": \"Twin\", \"annualReductionShare\": 0.1, \"upfrontCostPerTonne\": 50, \"annualNetRevenuePerTonne\": 0, \"implementationYears\": 1, \"lifetimeYears\": 5 }}],"),
            "clash");
        Action share = () => ScenarioLoader.LoadJson(Json("\"maximumAbatementShare\": 1.5,"), "share");

        clash.Should().Throw<ScenarioLoadException>().Which.Errors.Should().Contain(error => error.Contains(code, StringComparison.Ordinal) && error.Contains("more than once", StringComparison.Ordinal));
        share.Should().Throw<ScenarioLoadException>().Which.Errors.Should().Contain(error => error.Contains("maximumAbatementShare", StringComparison.Ordinal));
    }

    [Fact]
    public void Abatement_never_removes_more_than_the_units_maximum_share_of_its_emissions()
    {
        Simulation simulation = TestSimulation.Build(capital: 2_000_000_000m, maximumAbatementShare: 0.1m);
        Unit unit = simulation.FindUnit(1);
        simulation.Abatements.Implement(unit, unit.AbatementOptions.Single(option => option.Code == "P2"), year: 1);

        decimal emitted = simulation.Allocation.BausEmissionsFor(unit, 3);

        simulation.Abatements.ReductionsFor(unit, 3).Should().Be(emitted * 0.1m, "the project claims a fifth but the unit may abate only a tenth");
    }

    [Fact]
    public void Without_reimplement_a_project_that_has_run_its_life_cannot_be_bought_again()
    {
        Simulation simulation = TestSimulation.Build(years: 12);
        Unit unit = simulation.FindUnit(1);
        AbatementOption p3 = unit.AbatementOptions.Single(option => option.Code == "P3");
        simulation.Abatements.Implement(unit, p3, year: 1);

        simulation.Abatements.CanImplement(unit, p3, 12).Should().BeFalse();
        Action again = () => simulation.Abatements.Implement(unit, p3, year: 12);

        again.Should().Throw<InvalidOperationException>().WithMessage("*already been implemented*");
    }

    [Fact]
    public void With_reimplement_a_project_can_be_bought_again_once_it_has_expired_but_not_while_it_runs()
    {
        Simulation simulation = TestSimulation.Build(years: 12, allowReimplement: true);
        Unit unit = simulation.FindUnit(1);
        AbatementOption p3 = unit.AbatementOptions.Single(option => option.Code == "P3");
        ImplementedAbatement first = simulation.Abatements.Implement(unit, p3, year: 1);
        first.ExpiresAfterYear.Should().Be(11);

        simulation.Abatements.CanImplement(unit, p3, 11).Should().BeFalse("the first one still runs in year 11");
        Action early = () => simulation.Abatements.Implement(unit, p3, year: 11);
        early.Should().Throw<InvalidOperationException>();

        simulation.Abatements.CanImplement(unit, p3, 12).Should().BeTrue();
        ImplementedAbatement second = simulation.Abatements.Implement(unit, p3, year: 12);

        simulation.Abatements.For(unit).Should().Equal(first, second);
        simulation.Abatements.CanImplement(unit, p3, 12).Should().BeFalse("the second one is building");
    }
}
