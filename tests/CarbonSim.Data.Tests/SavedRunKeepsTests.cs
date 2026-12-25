using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace CarbonSim.Data.Tests;

/// <summary>
/// Parts of a run a save once lost or could not hold: where escrowed offsets came from, a project
/// bought again after it ran out, and the factor a unit's free allocation is scaled by.
/// </summary>
public sealed class SavedRunKeepsTests
{
    [Fact]
    public async Task Offsets_offered_for_sale_keep_the_system_they_came_from()
    {
        using SqliteTestDatabase database = new();
        TestTimeProvider time = new();
        SimulationRun run = SimulationRun.Create(ScenarioLoader.LoadJson(TwoSystems, "two systems"), time);
        run.Start();
        Company north = run.Simulation.Companies.Single(company => company.Name == "Northern Power");
        TradingSystem south = run.Simulation.TradingSystems[1];
        AllowanceLedger ledger = run.Simulation.ScopeOf(north).Ledger;
        ledger.Grant(north, Product.Offset, 100m);
        ledger.GrantOffsetsFrom(north, south, 400m);

        run.PlaceOrder(new OrderRequest(north.Units[0], Product.Offset, OrderSide.Sell, OrderKind.Limit, 300m, 100m));

        SimulationSnapshot saved = SimulationSnapshots.Capture(run.Simulation, run.Clock, run.Markets, run.Bots);
        saved.Systems[0].Ledger.Escrowed.Where(row => row.Volume > 0m && row.Product == ProductSnapshot.Offset)
            .Select(row => row.OriginSystemId)
            .Should().Equal([1, 2], "the sale has to reach into both pools for this test to mean anything");

        SimulationSnapshot loaded = await database.SaveAndLoadAsync(saved);

        loaded.Systems[0].Ledger.Escrowed.Should().BeEquivalentTo(saved.Systems[0].Ledger.Escrowed);
    }

    [Fact]
    public async Task A_project_bought_again_after_it_ran_out_can_be_saved()
    {
        using SqliteTestDatabase database = new();
        SimulationSnapshot captured = Capture(OneSystemRun());
        ImplementedAbatementSnapshot first = new(1, 0, "P1", 1, 1, 1, 1m);
        ImplementedAbatementSnapshot again = new(1, 0, "P1", 2, 2, 2, 2m);
        SimulationSnapshot saved = captured with
        {
            Systems = [captured.Systems[0] with { Abatements = captured.Systems[0].Abatements with { Projects = [first, again] } }],
        };

        SimulationSnapshot loaded = await database.SaveAndLoadAsync(saved);

        loaded.Systems[0].Abatements.Projects.Should().Equal(first, again);
    }

    [Fact]
    public async Task A_reloaded_run_shares_out_later_years_as_the_run_it_was_saved_from()
    {
        using SqliteTestDatabase database = new();
        SimulationRun run = OneSystemRun();
        RestoredSimulation restored = SimulationSnapshots.Restore(await database.SaveAndLoadAsync(Capture(run)), new TestTimeProvider());
        SimulationRun reloaded = SimulationRun.Restore(restored.Simulation, restored.Clock, restored.Markets, restored.Bots);
        FutureYearChange change = new() { AnnualCapReductionRate = 0.1m };

        run.ChangeFutureYears(change);
        reloaded.ChangeFutureYears(change);

        decimal[] played = [.. run.Simulation.Units.Select(unit => run.Simulation.Allocation.FreeAllocationFor(unit, 2))];
        decimal[] afterReload = [.. reloaded.Simulation.Units.Select(unit => reloaded.Simulation.Allocation.FreeAllocationFor(unit, 2))];

        afterReload.Should().Equal(played);
        played[0].Should().BeLessThan(played[1], "the first unit's allocation factor is lower");
    }

    [Fact]
    public async Task A_run_saved_before_the_last_migration_is_kept_by_it()
    {
        using SqliteTestDatabase database = new();
        SimulationSnapshot captured = Capture(OneSystemRun());
        ImplementedAbatementSnapshot project = new(1, 0, "P1", 1, 1, 1, 1m);
        SimulationSnapshot saved = captured with
        {
            Systems = [captured.Systems[0] with { Abatements = captured.Systems[0].Abatements with { Projects = [project] } }],
        };

        await database.SaveAndLoadAsync(saved);

        using (CarbonSimDbContext context = database.CreateContext())
        {
            await context.GetService<IMigrator>().MigrateAsync("SystemsMultiple");
            await context.Database.MigrateAsync();
        }

        using CarbonSimDbContext upgraded = database.CreateContext();
        SimulationSnapshot? loaded = await new EfSimulationRepository(upgraded).LoadAsync(saved.Id);

        loaded!.Systems[0].Abatements.Projects.Should().Equal(project);
        loaded.Systems[0].Units.Should().OnlyContain(unit => unit.AllocationFactor == 1m, "older saves did not keep the factor");
    }

    private static SimulationRun OneSystemRun()
    {
        SimulationRun run = SimulationRun.Create(ScenarioLoader.LoadJson(OneSystem, "one system"), new TestTimeProvider());
        run.Start();

        return run;
    }

    private static SimulationSnapshot Capture(SimulationRun run) =>
        SimulationSnapshots.Capture(run.Simulation, run.Clock, run.Markets, run.Bots);

    private static string System(string name, string companies) => $$"""
        {
          "name": "{{name}}",
          "parameters": {
            "cap": 4000000,
            "annualCapReductionRate": 0.03,
            "freeAllocationShare": 0.90,
            "years": 3,
            "offsetUsageLimit": 0.10,
            "bankingLimit": 1.00,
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
          "sectors": [ { "name": "Power", "emissionShare": 1.0, "abatementOptions": [ { "code": "P1", "name": "Efficiency", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 0, "lifetimeYears": 1 } ] } ],
          "companies": [ {{companies}} ]
        }
        """;

    private static string Company(string name, string unitSettings = "") => $$"""
        {
          "name": "{{name}}",
          "sector": "Power",
          "ownerKind": "human",
          "capital": 1000000000,
          "overdraftLimit": 0,
          "units": [ { "name": "{{name}} Unit", "baselineEmissions": 2000000, "normalOperatingProfit": 80000000{{unitSettings}} } ]
        }
        """;

    private static readonly string OneSystem = System(
        "One system",
        Company("Northern Power", """, "allocationFactor": 0.5, "allowReimplement": true""") + "," + Company("Southern Power"));

    private static readonly string TwoSystems =
        $$"""{ "name": "Two systems", "seed": 11, "systems": [ {{System("North ETS", Company("Northern Power"))}}, {{System("South ETS", Company("Southern Power"))}} ] }""";
}
