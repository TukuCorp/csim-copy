using CarbonSim.Engine.Domain;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Domain;

/// <summary>
/// Currency per exercise (admin #38): the code and symbol travel with the run instead of the
/// host-wide setting, so one box can play in dollars and the next in dong. Dollars stay the
/// default, which leaves every existing scenario and the golden file where they were.
/// </summary>
public sealed class ExerciseCurrencyTests
{
    [Fact]
    public void The_default_currency_is_dollars()
    {
        TestScenario.GreenParameters().CurrencyCode.Should().Be("USD");
        TestScenario.GreenParameters().CurrencySymbol.Should().Be("$");
    }

    [Fact]
    public void An_empty_code_is_invalid()
    {
        Parameters parameters = TestScenario.GreenParameters() with { CurrencyCode = " " };

        parameters.Validate().Should().ContainSingle().Which.Should().Contain("currencyCode");
    }

    [Fact]
    public void A_symbol_may_be_empty_but_not_longer_than_a_sign()
    {
        Parameters noSymbol = TestScenario.GreenParameters() with { CurrencySymbol = string.Empty };
        Parameters longSymbol = TestScenario.GreenParameters() with { CurrencySymbol = "DONG!" };

        noSymbol.Validate().Should().BeEmpty();
        longSymbol.Validate().Should().ContainSingle().Which.Should().Contain("currencySymbol");
    }
}
