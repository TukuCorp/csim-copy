using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Data.Tests;

/// <summary>
/// Two trading systems in one saved run. The round trip has to keep them apart: each system's cap,
/// ledger, auction, government and exchange come back as its own, and a company comes back in the
/// system it played in. The exercise is written as a scenario with a systems array, which is also how
/// a trainer will hand the host a multi-system file.
/// </summary>
public sealed class MultipleSystemRoundTripTests
{
    [Fact]
    public async Task Two_systems_come_back_apart_after_a_database_round_trip()
    {
        using SqliteTestDatabase database = new();
        Simulation simulation = ScenarioLoader.LoadJson(TwoSystems, "two systems");
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(simulation, time);
        run.Start();

        Company northCompany = simulation.Companies.Single(company => company.Name == "Northern Power");
        Company southCompany = simulation.Companies.Single(company => company.Name == "Southern Cement");
        TradingSystem northSystem = northCompany.System;
        TradingSystem southSystem = southCompany.System;

        run.Bid(northCompany.Units[0], 1, 150m, 100_000m);
        run.Bid(southCompany.Units[0], 1, 210m, 60_000m);
        time.Advance(TimeSpan.FromMinutes(3));
        run.Advance();

        SimulationSnapshot saved = SimulationSnapshots.Capture(simulation, run.Clock, run.Markets, run.Bots);

        saved.Systems.Should().HaveCount(2);

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        RestoredSimulation restored = SimulationSnapshots.Restore(loaded, time);

        loaded.Systems.Should().HaveCount(2);
        restored.Markets.Should().HaveCount(2);

        Company north = restored.Simulation.Companies.Single(company => company.Name == "Northern Power");
        Company south = restored.Simulation.Companies.Single(company => company.Name == "Southern Cement");
        TradingSystemScope northScope = restored.Simulation.ScopeOf(north);
        TradingSystemScope southScope = restored.Simulation.ScopeOf(south);

        northScope.TradingSystem.Name.Should().Be(northSystem.Name);
        southScope.TradingSystem.Name.Should().Be(southSystem.Name);
        northScope.Allocation.CapForYear(1).Should().Be(simulation.ScopeOf(northCompany).Allocation.CapForYear(1));
        southScope.Allocation.CapForYear(1).Should().Be(simulation.ScopeOf(southCompany).Allocation.CapForYear(1));
        northScope.Government.Revenue.Should().Be(150m * 100_000m);
        southScope.Government.Revenue.Should().Be(180m * 60_000m);
        northScope.Ledger.Available(north, Product.Allowance(1))
            .Should().Be(simulation.ScopeOf(northCompany).Ledger.Available(northCompany, Product.Allowance(1)));

        // Capturing the restored run has to produce what was saved: the two systems and every table
        // behind them, in the same order.
        SimulationSnapshot recaptured = SimulationSnapshots.Capture(
            restored.Simulation,
            restored.Clock,
            restored.Markets,
            restored.Bots);

        recaptured.Should().BeEquivalentTo(saved);
    }

    [Fact]
    public void A_scenario_without_a_systems_array_still_loads_as_one_system()
    {
        Simulation simulation = ScenarioLoader.LoadJson(SingleSystem, "single system");

        simulation.TradingSystems.Should().ContainSingle();
        simulation.TradingSystem.Name.Should().Be("One system");
        simulation.Companies.Should().ContainSingle();
        simulation.Companies[0].System.Should().BeSameAs(simulation.TradingSystem);
    }

    private static async Task<SimulationSnapshot> SaveAndLoad(SqliteTestDatabase database, SimulationSnapshot snapshot)
    {
        using (CarbonSimDbContext context = database.CreateContext())
        {
            await new EfSimulationRepository(context).SaveAsync(snapshot);
        }

        using (CarbonSimDbContext context = database.CreateContext())
        {
            SimulationSnapshot? loaded = await new EfSimulationRepository(context).LoadAsync(snapshot.Id);

            return loaded ?? throw new InvalidOperationException("The saved run did not load back.");
        }
    }

    private const string Rules = """
        "annualCapReductionRate": 0.03,
        "freeAllocationShare": 0.90,
        "years": 3,
        "offsetUsageLimit": 0.10,
        "bankingLimit": 1.00,
        "penaltyPerTonne": 300,
        "penaltyAllowanceDebit": 1,
        "auctionsPerYear": 4,
        "yearLengthMinutes": 20,
        "auctionDurationMinutes": 3,
        "volatilityBand": 0.10,
        "overdraftInterestRate": 0.07,
        "forwardVintageShare": 0
        """;

    private static readonly string SingleSystem = """
        {
          "name": "One system",
          "seed": 3,
          "parameters": {
            "cap": 4000000,
            "auctionFloorPrice": 100,
            "auctionCeilingPrice": 300,
            {{RULES}},
            "bausGrowthBySector": [ { "sector": "Power", "minAnnualRate": 0.02, "maxAnnualRate": 0.06 } ]
          },
          "sectors": [ { "name": "Power", "emissionShare": 1.0, "abatementOptions": [ { "code": "P1", "name": "Efficiency", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 1, "lifetimeYears": 10 } ] } ],
          "companies": [
            {
              "name": "Northern Power",
              "sector": "Power",
              "ownerKind": "human",
              "capital": 1000000000,
              "overdraftLimit": 0,
              "units": [ { "name": "North Unit", "baselineEmissions": 2000000, "normalOperatingProfit": 80000000 } ]
            }
          ]
        }
        """.Replace("{{RULES}}", Rules);

    private static readonly string TwoSystems = """
        {
          "name": "Two systems",
          "seed": 11,
          "systems": [
            {
              "name": "North ETS",
              "parameters": {
                "cap": 4000000,
                "auctionFloorPrice": 100,
                "auctionCeilingPrice": 300,
                {{RULES}},
                "bausGrowthBySector": [ { "sector": "Power", "minAnnualRate": 0.02, "maxAnnualRate": 0.06 } ]
              },
              "sectors": [ { "name": "Power", "emissionShare": 1.0, "abatementOptions": [ { "code": "P1", "name": "Efficiency", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 1, "lifetimeYears": 10 } ] } ],
              "companies": [
                {
                  "name": "Northern Power",
                  "sector": "Power",
                  "ownerKind": "human",
                  "capital": 1000000000,
                  "overdraftLimit": 0,
                  "units": [ { "name": "North Unit", "baselineEmissions": 2000000, "normalOperatingProfit": 80000000 } ]
                }
              ]
            },
            {
              "name": "South ETS",
              "parameters": {
                "cap": 6000000,
                "auctionFloorPrice": 180,
                "auctionCeilingPrice": 400,
                {{RULES}},
                "bausGrowthBySector": [ { "sector": "Cement", "minAnnualRate": 0.02, "maxAnnualRate": 0.04 } ]
              },
          "sectors": [ { "name": "Cement", "emissionShare": 1.0, "abatementOptions": [ { "code": "P1", "name": "Efficiency", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 1, "lifetimeYears": 10 } ] } ],
              "companies": [
                {
                  "name": "Southern Cement",
                  "sector": "Cement",
                  "ownerKind": "human",
                  "capital": 1000000000,
                  "overdraftLimit": 0,
                  "units": [ { "name": "South Unit", "baselineEmissions": 5500000, "normalOperatingProfit": 220000000 } ]
                }
              ]
            }
          ]
        }
        """.Replace("{{RULES}}", Rules);
}
