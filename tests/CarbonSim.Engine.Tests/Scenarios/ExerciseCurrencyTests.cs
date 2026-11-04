using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Scenarios;

/// <summary>
/// The currency an exercise is shown in (console #38; catalog `CurrencyCode`, `CurrencySymbol`,
/// `ExchangeRate`) belongs to the exercise rather than to the host. The engine still keeps every
/// amount in one unit; the exercise only says what the screens call it and how many of the shown
/// currency one engine unit is worth. An exercise that names none is shown in the host's currency.
/// </summary>
public sealed class ExerciseCurrencyTests
{
    private static readonly string Json = File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"));

    private static string WithParameters(string fields) =>
        Json.Replace("\"forwardVintageShare\":", fields + " \"forwardVintageShare\":", StringComparison.Ordinal);

    [Fact]
    public void An_exercise_that_names_no_currency_leaves_it_to_the_host()
    {
        Parameters rules = ScenarioLoader.LoadJson(Json, "currency-unset").Rules;

        rules.CurrencyCode.Should().BeNull();
        rules.CurrencySymbol.Should().BeNull();
        rules.ExchangeRate.Should().Be(1m);
    }

    [Fact]
    public void A_scenario_names_its_code_symbol_and_rate_and_a_save_keeps_them()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            WithParameters("\"currencyCode\": \"vnd\", \"currencySymbol\": \"₫\", \"exchangeRate\": 25000,"),
            "currency");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        simulation.Rules.CurrencyCode.Should().Be("VND", "a code is written in capitals whatever the file says");
        simulation.Rules.CurrencySymbol.Should().Be("₫");
        simulation.Rules.ExchangeRate.Should().Be(25_000m);

        Parameters restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation.Rules;

        restored.CurrencyCode.Should().Be("VND");
        restored.CurrencySymbol.Should().Be("₫");
        restored.ExchangeRate.Should().Be(25_000m);
    }

    [Theory]
    [InlineData("\"currencyCode\": \"DOLLARS\",", "currencyCode")]
    [InlineData("\"currencyCode\": \"U1D\",", "currencyCode")]
    [InlineData("\"currencyCode\": \"EUR\", \"exchangeRate\": 0,", "exchangeRate")]
    [InlineData("\"currencyCode\": \"EUR\", \"currencySymbol\": \"euros!\",", "currencySymbol")]
    [InlineData("\"currencySymbol\": \"€\",", "currencyCode")]
    [InlineData("\"exchangeRate\": 2,", "currencyCode")]
    public void A_currency_that_cannot_be_shown_is_refused_by_name(string fields, string named)
    {
        Action load = () => ScenarioLoader.LoadJson(WithParameters(fields), "currency-bad");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains(named, StringComparison.Ordinal));
    }

    [Fact]
    public void A_code_with_its_symbol_and_the_plain_rate_is_fine()
    {
        (TestSimulation.Parameters() with { CurrencyCode = "EUR", CurrencySymbol = "€" })
            .Validate().Should().BeEmpty();
    }
}
