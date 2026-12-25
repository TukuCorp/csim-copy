using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// Designing several trading systems on the setup screen: adding one, copying one, renaming one,
/// putting companies into one, and refusing the edits that would leave the exercise unplayable. The
/// draft writes a scenario file the engine's own loader builds, which is what these tests check.
/// </summary>
public sealed class ScenarioDraftSystemsTests
{
    [Fact]
    public void Adding_a_system_and_moving_a_company_writes_a_file_the_engine_loads_as_two_systems()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem);

        DraftSystem added = draft.AddSystem("South ETS");
        DraftCompany company = draft.Companies.Last();
        draft.AssignCompany(company, added.Id!.Value);

        draft.Companies.Should().ContainSingle("the first system keeps the company it started with");
        added.Companies.Should().ContainSingle().Which.Should().BeSameAs(company);

        Simulation simulation = ScenarioLoader.LoadJson(draft.ToJson(), "draft");
        simulation.TradingSystems.Should().HaveCount(2);
        simulation.TradingSystems[1].Name.Should().Be("South ETS");
        simulation.Companies.Single(candidate => candidate.Name == "Northern Gas").System.Name.Should().Be("South ETS");
    }

    [Fact]
    public void Duplicating_a_system_copies_its_rules_and_companies_under_a_new_number()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem);

        DraftSystem copy = draft.DuplicateSystem(1, "Vietnam pilot (2)");

        copy.Id.Should().NotBe(1);
        copy.Parameters!.Cap.Should().Be(draft.Parameters.Cap);
        copy.Companies.Should().HaveCount(2);
        draft.Companies.Should().HaveCount(2, "the original keeps its companies");

        // Two systems with the same company name would confuse the host, so the copy is valid but the
        // loader refuses the duplicate name until one of them is renamed.
        Action load = () => ScenarioLoader.LoadJson(draft.ToJson(), "draft");
        load.Should().Throw<ScenarioLoadException>().WithMessage("*more than once*");
    }

    [Fact]
    public void Renaming_the_first_system_renames_the_exercise()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem);

        draft.RenameSystem(1, "North ETS");

        draft.Name.Should().Be("North ETS");
        ScenarioLoader.LoadJson(draft.ToJson(), "draft").TradingSystems[0].Name.Should().Be("North ETS");
    }

    [Fact]
    public void A_system_that_still_has_companies_cannot_be_removed()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem);
        DraftSystem added = draft.AddSystem("South ETS");
        draft.AssignCompany(draft.Companies.Last(), added.Id!.Value);

        Action remove = () => draft.DeleteSystem(added.Id!.Value);

        remove.Should().Throw<InvalidOperationException>().WithMessage("*companies*");
        draft.Systems.Should().ContainSingle();
    }

    [Fact]
    public void The_first_and_the_last_system_are_kept()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem);

        Action removeFirst = () => draft.DeleteSystem(1);
        removeFirst.Should().Throw<InvalidOperationException>();

        DraftSystem extra = draft.AddSystem("South ETS");
        draft.DeleteSystem(extra.Id!.Value);
        draft.Systems.Should().BeEmpty();
    }

    [Fact]
    public void The_limit_on_offsets_from_other_systems_survives_the_setup_screen()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(OneSystem.Replace("\"cap\":", "\"offsetsFromOtherSystemsLimit\": 0.05, \"cap\":", StringComparison.Ordinal));

        ScenarioLoader.LoadJson(draft.ToJson(), "draft").Rules.OffsetsFromOtherSystemsLimit.Should().Be(0.05m);
    }

    private const string OneSystem = """
        {
          "name": "Vietnam pilot",
          "seed": 7,
          "parameters": {
            "cap": 4000000,
            "annualCapReductionRate": 0.03,
            "freeAllocationShare": 0.90,
            "years": 3,
            "offsetUsageLimit": 0.10,
            "bankingLimit": 1.0,
            "penaltyPerTonne": 300,
            "penaltyAllowanceDebit": 1,
            "auctionFloorPrice": 100,
            "auctionCeilingPrice": 300,
            "auctionsPerYear": 4,
            "yearLengthMinutes": 20,
            "auctionDurationMinutes": 3,
            "volatilityBand": 0.10,
            "overdraftInterestRate": 0.07,
            "bausGrowthBySector": [ { "sector": "Power", "minAnnualRate": 0.02, "maxAnnualRate": 0.06 } ]
          },
          "sectors": [
            {
              "name": "Power",
              "emissionShare": 1.0,
              "abatementOptions": [ { "code": "P1", "name": "Efficiency", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 1, "lifetimeYears": 10 } ]
            }
          ],
          "companies": [
            {
              "name": "Northern Power",
              "sector": "Power",
              "ownerKind": "human",
              "capital": 1000000000,
              "overdraftLimit": 0,
              "units": [ { "name": "North Unit", "baselineEmissions": 2000000, "normalOperatingProfit": 80000000 } ]
            },
            {
              "name": "Northern Gas",
              "sector": "Power",
              "ownerKind": "human",
              "capital": 900000000,
              "overdraftLimit": 0,
              "units": [ { "name": "Gas Unit", "baselineEmissions": 1200000, "normalOperatingProfit": 50000000 } ]
            }
          ]
        }
        """;
}
