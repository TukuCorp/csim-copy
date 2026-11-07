using System.Text.Json.Nodes;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// Scenario loading for Batch G: intensity benchmarks with per-unit outputs (B12), per-sector
/// AI distribution (#30) and a currency per exercise (#38). All three are optional; a file
/// that says nothing about them loads exactly as before.
/// </summary>
public sealed class BatchGLoaderTests
{
    private const string Valid = """
        {
          "name": "Batch G scenario",
          "seed": 7,
          "parameters": {
            "cap": 1000000,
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
            "bausGrowthBySector": [
              { "sector": "Power", "minAnnualRate": 0.02, "maxAnnualRate": 0.06 }
            ]
          },
          "sectors": [
            {
              "name": "Power",
              "emissionShare": 1.0,
              "abatementOptions": [
                { "code": "P1", "name": "Boiler retrofit", "annualReductionShare": 0.05, "upfrontCostPerTonne": 100, "annualNetRevenuePerTonne": -2, "implementationYears": 1, "lifetimeYears": 10 }
              ]
            }
          ],
          "companies": [
            {
              "name": "Gen Co",
              "sector": "Power",
              "ownerKind": "human",
              "capital": 500000000,
              "overdraftLimit": 0,
              "units": [ { "name": "Unit 1", "baselineEmissions": 600000, "normalOperatingProfit": 24000000 } ]
            }
          ]
        }
        """;

    private static string With(Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(Valid)!.AsObject();
        mutate(root);
        return root.ToJsonString();
    }

    [Fact]
    public void Loads_an_intensity_benchmark_with_per_unit_outputs()
    {
        string json = With(root =>
        {
            root["sectors"]!.AsArray()[0]!["intensityBenchmark"] = 0.5m;
            root["companies"]!.AsArray()[0]!["units"]!.AsArray()[0]!["annualOutput"] = 1_000_000m;
        });

        Simulation simulation = ScenarioLoader.LoadJson(json, "test.json");

        simulation.FindSector("Power").IntensityBenchmark.Should().Be(0.5m);
        simulation.FindUnit(1).AnnualOutput.Should().Be(1_000_000m);
        simulation.Allocation.FreeAllocationFor(simulation.FindUnit(1), 1).Should().Be(500_000m);
    }

    [Fact]
    public void A_benchmark_without_an_output_is_rejected()
    {
        string json = With(root => root["sectors"]!.AsArray()[0]!["intensityBenchmark"] = 0.5m);

        Action load = () => ScenarioLoader.LoadJson(json, "test.json");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().ContainSingle()
            .Which.Should().Contain("annualOutput").And.Contain("Unit 1");
    }

    [Fact]
    public void A_benchmark_that_does_not_leave_any_auction_volume_is_rejected()
    {
        string json = With(root =>
        {
            root["sectors"]!.AsArray()[0]!["intensityBenchmark"] = 5m;
            root["companies"]!.AsArray()[0]!["units"]!.AsArray()[0]!["annualOutput"] = 1_000_000m;
        });

        Action load = () => ScenarioLoader.LoadJson(json, "test.json");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().ContainSingle()
            .Which.Should().Contain("auction");
    }

    [Fact]
    public void Loads_a_sector_ai_share_and_difficulty()
    {
        string json = With(root =>
        {
            root["sectors"]!.AsArray()[0]!["aiShare"] = 0.5m;
            root["sectors"]!.AsArray()[0]!["aiDifficulty"] = "Easy";
        });

        Simulation simulation = ScenarioLoader.LoadJson(json, "test.json");

        simulation.FindSector("Power").AiShare.Should().Be(0.5m);
        simulation.FindSector("Power").AiDifficulty.Should().Be(BotDifficulty.Easy);
    }

    [Fact]
    public void Rejects_an_ai_share_outside_zero_and_one()
    {
        string json = With(root => root["sectors"]!.AsArray()[0]!["aiShare"] = 1.5m);

        Action load = () => ScenarioLoader.LoadJson(json, "test.json");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("aiShare", StringComparison.Ordinal));
    }

    [Fact]
    public void Loads_a_currency_per_exercise_and_defaults_to_dollars()
    {
        Simulation withCurrency = ScenarioLoader.LoadJson(With(root =>
        {
            root["parameters"]!["currencyCode"] = "EUR";
            root["parameters"]!["currencySymbol"] = "\u20AC";
        }), "test.json");

        withCurrency.Rules.CurrencyCode.Should().Be("EUR");
        withCurrency.Rules.CurrencySymbol.Should().Be("\u20AC");

        Simulation plain = ScenarioLoader.LoadJson(Valid, "test.json");

        plain.Rules.CurrencyCode.Should().Be("USD");
        plain.Rules.CurrencySymbol.Should().Be("$");
    }

    [Fact]
    public void Rejects_an_empty_currency_code()
    {
        string json = With(root => root["parameters"]!["currencyCode"] = "");

        Action load = () => ScenarioLoader.LoadJson(json, "test.json");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().ContainSingle()
            .Which.Should().Contain("currencyCode");
    }
}
