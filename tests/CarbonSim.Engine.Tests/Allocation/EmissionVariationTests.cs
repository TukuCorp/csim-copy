using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// The original's "Emission Variation Range" (glossary, Simulation Configuration; catalog
/// `ComplianceObligationVariationsApplied`): a unit's emissions for a year turn out somewhat above or
/// below the forecast. The variation is drawn from the run's seeded stream when the year begins, so
/// the players trade on the year's actual obligation and a replay draws the same. With no range
/// nothing is drawn and the run is the one it always was.
/// </summary>
public sealed class EmissionVariationTests
{
    [Fact]
    public void Without_a_range_a_year_begins_on_the_forecast_and_draws_nothing()
    {
        Simulation simulation = TestSimulation.Build();
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        decimal[] forecast = Forecasts(simulation, 1);
        ulong stream = simulation.Random.State;

        run.Start();

        Forecasts(simulation, 1).Should().Equal(forecast);
        simulation.Random.State.Should().Be(stream, "a draw would move every later draw in the run");
    }

    [Fact]
    public void With_a_range_each_years_emissions_move_up_or_down_inside_it_when_the_year_begins()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { EmissionVariationRange = 0.10m });
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        decimal[][] forecast = [.. Enumerable.Range(1, 3).Select(year => Forecasts(simulation, year))];
        List<decimal> moves = [];

        run.Start();

        Forecasts(simulation, 2).Should().Equal(forecast[1], "a year not yet begun keeps its forecast");

        for (int year = 1; year <= 3; year++)
        {
            if (year > 1)
            {
                run.RequestHalt();
                run.EndYear();
                run.BeginNextYear();
            }

            decimal[] actual = Forecasts(simulation, year);

            for (int index = 0; index < actual.Length; index++)
            {
                actual[index].Should().BeInRange(
                    Math.Round(forecast[year - 1][index] * 0.90m),
                    Math.Round(forecast[year - 1][index] * 1.10m));
                moves.Add(actual[index] - forecast[year - 1][index]);
            }
        }

        moves.Should().Contain(move => move > 0m).And.Contain(move => move < 0m);
    }

    [Fact]
    public void The_years_obligation_is_measured_on_the_varied_emissions()
    {
        Simulation simulation = TestSimulation.Build(rules: rules => rules with { EmissionVariationRange = 0.10m });
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());
        Company company = simulation.FindCompany(1);

        run.Start();
        decimal actual = company.Units.Sum(unit => simulation.Allocation.BausEmissionsFor(unit, 1));
        run.RequestHalt();
        run.EndYear();

        CompanyCompliance result = simulation.Compliance.For(company, 1)!;

        result.Obligation.Should().Be(actual);
        actual.Should().NotBe(2 * TestSimulation.PowerUnitBaseline);
    }

    [Fact]
    public void The_same_seed_draws_the_same_variation()
    {
        Forecasts(Begun(seed: 7), 1).Should().Equal(Forecasts(Begun(seed: 7), 1));
        Forecasts(Begun(seed: 7), 1).Should().NotEqual(Forecasts(Begun(seed: 8), 1));
    }

    [Fact]
    public void A_range_must_be_between_0_and_1()
    {
        (TestSimulation.Parameters() with { EmissionVariationRange = -0.1m }).Validate()
            .Should().Contain(error => error.Contains("emissionVariationRange", StringComparison.Ordinal));
        (TestSimulation.Parameters() with { EmissionVariationRange = 1m }).Validate()
            .Should().Contain(error => error.Contains("emissionVariationRange", StringComparison.Ordinal));
    }

    private static Simulation Begun(ulong seed)
    {
        Simulation simulation = TestSimulation.Build(seed: seed, rules: rules => rules with { EmissionVariationRange = 0.10m });
        SimulationRun.Create(simulation, new TestTimeProvider()).Start();

        return simulation;
    }

    private static decimal[] Forecasts(Simulation simulation, int year) =>
        [.. simulation.Units.OrderBy(unit => unit.Id).Select(unit => simulation.Allocation.BausEmissionsFor(unit, year))];
}
