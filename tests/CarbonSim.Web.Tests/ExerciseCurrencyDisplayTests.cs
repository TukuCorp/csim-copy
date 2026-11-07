using FluentAssertions;

namespace CarbonSim.Web.Tests;

/// <summary>
/// Currency per exercise (admin #38): the run names its own code and symbol, and the screens
/// show every money figure in it. Amounts are already in that currency, so nothing converts.
/// </summary>
public sealed class ExerciseCurrencyDisplayTests
{
    [Fact]
    public void An_exercise_currency_shows_amounts_with_its_code_and_no_conversion()
    {
        using CultureScope culture = new("en-US");

        CurrencyDisplay display = CurrencyDisplay.ForExercise("EUR", "\u20AC");

        display.Code.Should().Be("EUR");
        display.Symbol.Should().Be("\u20AC");
        display.ToDisplay(1_000m).Should().Be(1_000m);
        display.Money(1_250_000m).Should().Be("1,250,000 EUR");
        display.Money2(1234.5m).Should().Be("1,234.50 EUR");
        display.Price(104.5m).Should().Be("104.50 EUR");
    }

    [Fact]
    public void An_exercise_without_a_symbol_shows_only_its_code()
    {
        using CultureScope culture = new("en-US");

        CurrencyDisplay display = CurrencyDisplay.ForExercise("VND", string.Empty);

        display.Money(25_000_000m).Should().Be("25,000,000 VND");
    }

    [Fact]
    public void An_empty_code_falls_back_to_the_internal_unit()
    {
        CurrencyDisplay display = CurrencyDisplay.ForExercise(" ", "$");

        display.Code.Should().Be(CurrencyDisplay.Usd);
    }
}
