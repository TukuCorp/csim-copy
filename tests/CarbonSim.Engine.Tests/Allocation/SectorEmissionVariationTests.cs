using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Allocation;

/// <summary>
/// A sector's own emission variation range (catalog `EmissionVariationRange` on the sector
/// configuration): a sector that sets one varies by it, whatever the system's range; a sector that
/// sets none takes the system's, so with no ranges anywhere nothing is drawn, as before.
/// </summary>
public sealed class SectorEmissionVariationTests
{
    [Fact]
    public void Only_the_sector_with_a_range_varies_when_the_system_has_none()
    {
        Simulation simulation = Build(powerRange: 0.10m);
        decimal[] power = Forecasts(simulation, "Power");
        decimal[] cement = Forecasts(simulation, "Cement");

        SimulationRun.Create(simulation, new TestTimeProvider()).Start();

        Forecasts(simulation, "Power").Should().NotEqual(power);
        Forecasts(simulation, "Cement").Should().Equal(cement);
    }

    [Fact]
    public void A_sector_range_of_zero_keeps_the_sector_on_its_forecast_when_the_system_varies()
    {
        Simulation simulation = Build(powerRange: 0m, systemRange: 0.10m);
        decimal[] power = Forecasts(simulation, "Power");
        decimal[] cement = Forecasts(simulation, "Cement");

        SimulationRun.Create(simulation, new TestTimeProvider()).Start();

        Forecasts(simulation, "Power").Should().Equal(power);
        Forecasts(simulation, "Cement").Should().NotEqual(cement);
    }

    [Fact]
    public void A_sector_range_must_be_between_0_and_1()
    {
        Action build = () => _ = new Sector("Steel", 0.1m, emissionVariationRange: 1m);

        build.Should().Throw<ArgumentOutOfRangeException>();
    }

    private static Simulation Build(decimal powerRange, decimal systemRange = 0m)
    {
        Simulation template = TestSimulation.Build(rules: rules => rules with { EmissionVariationRange = systemRange });
        Sector power = new("Power", TestSimulation.PowerShare, TestSimulation.PowerMenu, emissionVariationRange: powerRange);
        Sector cement = new("Cement", TestSimulation.CementShare, TestSimulation.CementMenu);
        Player human = new(1, "Player", PlayerKind.Human);
        Company first = new(1, "Power company", power, human, TestSimulation.CompanyCapital, 0m);
        Company second = new(2, "Cement company", cement, human, TestSimulation.CompanyCapital, 0m);
        first.AddUnit(new Unit(1, "Power unit", first, TestSimulation.PowerUnitBaseline, AbatementMenu.For(power, TestSimulation.PowerUnitBaseline), 0m));
        first.AddUnit(new Unit(2, "Power unit 2", first, TestSimulation.PowerUnitBaseline, AbatementMenu.For(power, TestSimulation.PowerUnitBaseline), 0m));
        second.AddUnit(new Unit(3, "Cement unit", second, TestSimulation.CementUnitBaseline, AbatementMenu.For(cement, TestSimulation.CementUnitBaseline), 0m));

        return Simulation.Create(
            "Sector variation",
            1,
            [new TradingSystem(1, "ETS", template.Rules, [power, cement], [first, second])],
            [human]);
    }

    private static decimal[] Forecasts(Simulation simulation, string sector) =>
        [.. simulation.Units.Where(unit => unit.Sector.Name == sector).OrderBy(unit => unit.Id)
            .Select(unit => simulation.Allocation.BausEmissionsFor(unit, 1))];
}
