using CarbonSim.Data;
using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Data.Tests;

/// <summary>
/// I6: a company's holdings are split between its units, and that split is state a save has to keep.
/// The shipped scenario gives every company one unit, so the run here is the smallest scenario with
/// two units in one company, loaded through the same loader the host uses.
/// </summary>
public sealed class UnitAllotmentRoundTripTests
{
    private const string Scenario = """
        {
          "name": "Two-unit allotment exercise",
          "seed": 7,
          "parameters": {
            "cap": 1000000,
            "annualCapReductionRate": 0.01,
            "freeAllocationShare": 0.9,
            "years": 2,
            "offsetUsageLimit": 0.1,
            "bankingLimit": 1,
            "penaltyPerTonne": 300,
            "penaltyAllowanceDebit": 1,
            "auctionFloorPrice": 100,
            "auctionCeilingPrice": 300,
            "auctionsPerYear": 2,
            "yearLengthMinutes": 10,
            "auctionDurationMinutes": 2,
            "volatilityBand": 0.1,
            "overdraftInterestRate": 0.07,
            "bausGrowthBySector": [
              { "sector": "Power", "minAnnualRate": 0.0, "maxAnnualRate": 0.0 }
            ]
          },
          "sectors": [
            {
              "name": "Power",
              "emissionShare": 1.0,
              "abatementOptions": [
                {
                  "code": "P1",
                  "name": "Boiler efficiency",
                  "annualReductionShare": 0.05,
                  "upfrontCostPerTonne": 100,
                  "annualNetRevenuePerTonne": -2,
                  "implementationYears": 1,
                  "lifetimeYears": 10
                }
              ]
            }
          ],
          "companies": [
            {
              "name": "Cong ty Dien luc Hai Don vi",
              "sector": "Power",
              "ownerKind": "human",
              "capital": 5000000,
              "overdraftLimit": 0,
              "units": [
                { "name": "Don vi A", "baselineEmissions": 400000, "allocationFactor": 1.0, "offsetSupplyShare": 0.05 },
                { "name": "Don vi B", "baselineEmissions": 600000, "allocationFactor": 1.0, "offsetSupplyShare": 0.05 }
              ]
            }
          ]
        }
        """;

    [Fact]
    public async Task A_transfer_between_units_survives_a_save_and_a_reload()
    {
        using SqliteTestDatabase database = new();
        Simulation simulation = ScenarioLoader.LoadJson(Scenario, "allotment-round-trip");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        run.Start();

        Unit from = simulation.Units.Single(unit => unit.Name == "Don vi A");
        Unit to = simulation.Units.Single(unit => unit.Name == "Don vi B");
        Product vintage = Product.Allowance(1);
        decimal fromBefore = simulation.Allotments.Allotted(from, vintage);

        run.TransferBetweenUnits(from, to, vintage, 10_000m);

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);
        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        RestoredSimulation restored = SimulationSnapshots.Restore(loaded, new TestTimeProvider());

        Unit replayedFrom = restored.Simulation.FindUnit(from.Id);
        Unit replayedTo = restored.Simulation.FindUnit(to.Id);

        restored.Simulation.Allotments.Allotted(replayedFrom, vintage).Should().Be(fromBefore - 10_000m);
        restored.Simulation.Allotments.Allotted(replayedTo, vintage).Should().Be(
            simulation.Allotments.Allotted(to, vintage),
            "the tonnage the transfer moved onto the second unit is still there after the reload");
    }

    private static async Task<SimulationSnapshot> SaveAndLoad(SqliteTestDatabase database, SimulationSnapshot snapshot)
    {
        await using (CarbonSimDbContext context = database.CreateContext())
        {
            await new EfSimulationRepository(context).SaveAsync(snapshot);
        }

        await using (CarbonSimDbContext context = database.CreateContext())
        {
            SimulationSnapshot? loaded = await new EfSimulationRepository(context).LoadAsync(snapshot.Id);

            loaded.Should().NotBeNull();

            return loaded!;
        }
    }
}
