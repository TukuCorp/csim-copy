using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Compliance;

/// <summary>
/// The spec's penalty multiplier (Spec p4; catalog `CarbonPenaltyMultiplier`): optionally, the cash
/// penalty per tonne follows the market, a multiple of the year's average allowance price, with the
/// fixed rate kept as its floor. Off (zero), the fixed rate is the whole rule, as it always was.
/// </summary>
public sealed class PenaltyMultiplierTests
{
    private const decimal Obligation = 4_000_000m;
    private const decimal FixedRate = 300m;

    private static (Simulation Simulation, Company Company) Build(decimal multiplier, decimal? tradedAt)
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { CarbonPenaltyMultiplier = multiplier });
        TestSimulation.Running(simulation);
        Company company = simulation.FindCompany(1);

        if (tradedAt is { } price)
        {
            simulation.Journal.Record(TradeChannel.Exchange, Product.Allowance(1), price, 1_000m, company, simulation.FindCompany(2));
        }

        return (simulation, company);
    }

    [Fact]
    public void Without_a_multiplier_the_fixed_rate_is_charged_whatever_the_market_did()
    {
        (Simulation simulation, Company company) = Build(multiplier: 0m, tradedAt: 400m);

        simulation.Compliance.PenaltyRate(1).Should().Be(FixedRate);
        simulation.Compliance.Plan(company, 1).EstimatedPenalty.Should().Be(Obligation * FixedRate);
    }

    [Fact]
    public void A_multiplier_charges_that_multiple_of_the_years_average_price_when_it_is_above_the_fixed_rate()
    {
        (Simulation simulation, Company company) = Build(multiplier: 2m, tradedAt: 200m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        simulation.Compliance.PenaltyRate(1).Should().Be(400m);
        result.PenaltyCash.Should().Be(Obligation * 400m);
    }

    [Fact]
    public void The_fixed_rate_stays_the_floor_when_the_market_multiple_is_below_it()
    {
        (Simulation simulation, Company company) = Build(multiplier: 2m, tradedAt: 100m);

        simulation.Compliance.PenaltyRate(1).Should().Be(FixedRate, "twice 100 is less than the fixed 300");
        simulation.Compliance.Plan(company, 1).EstimatedPenalty.Should().Be(Obligation * FixedRate);
    }

    [Fact]
    public void A_year_with_no_trades_charges_the_fixed_rate()
    {
        (Simulation simulation, _) = Build(multiplier: 3m, tradedAt: null);

        simulation.Compliance.PenaltyRate(1).Should().Be(FixedRate);
    }

    [Fact]
    public void A_negative_multiplier_is_refused()
    {
        (TestSimulation.Parameters() with { CarbonPenaltyMultiplier = -1m }).Validate()
            .Should().Contain(error => error.Contains("carbonPenaltyMultiplier", StringComparison.Ordinal));
    }
}
