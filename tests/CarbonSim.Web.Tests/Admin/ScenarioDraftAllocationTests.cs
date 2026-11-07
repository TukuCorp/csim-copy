using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// B3: a downloaded-then-uploaded scenario keeps each unit's allocation factor unchanged. The
/// factor rides the draft round trip untouched, like baseline emissions, because the setup screen
/// offers no control that edits it.
/// </summary>
public sealed class ScenarioDraftAllocationTests
{
    [Fact]
    public void A_draft_round_trip_keeps_each_unit_allocation_factor()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(Scenario);

        ScenarioDraft again = ScenarioDraft.Parse(draft.ToJson());

        again.Companies.Should().HaveCount(2);
        again.Companies[0].Units[0].AllocationFactor.Should().Be(0.9444m);
        again.Companies[0].Units[1].AllocationFactor.Should().Be(1.5m);
        again.Companies[1].Units[0].AllocationFactor.Should().BeNull("an absent factor stays absent");

        ScenarioLoader.LoadJson(again.ToJson(), "round-trip")
            .Units.Should().Contain(unit => unit.AllocationFactor == 0.9444m);
    }

    private const string Scenario = """
    {
      "name": "Allocation pin",
      "seed": 11,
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
          "name": "Delta Power",
          "sector": "Power",
          "ownerKind": "human",
          "capital": 1000000000,
          "overdraftLimit": 0,
          "units": [
            { "name": "Delta 1", "baselineEmissions": 2000000, "normalOperatingProfit": 80000000, "allocationFactor": 0.9444 },
            { "name": "Delta 2", "baselineEmissions": 1200000, "normalOperatingProfit": 50000000, "allocationFactor": 1.5 }
          ]
        },
        {
          "name": "Red River Power",
          "sector": "Power",
          "ownerKind": "human",
          "capital": 900000000,
          "overdraftLimit": 0,
          "units": [
            { "name": "Red 1", "baselineEmissions": 1200000, "normalOperatingProfit": 50000000 }
          ]
        }
      ]
    }
    """;
}
