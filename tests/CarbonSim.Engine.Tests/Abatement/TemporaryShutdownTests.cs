using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Finance;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Abatement;

/// <summary>
/// The glossary's temporary shutdown: a unit taken out of service for one year emits nothing that
/// year, cannot be brought back, and earns nothing either - a plant that does not run does not make
/// its operating profit.
/// </summary>
public sealed class TemporaryShutdownTests
{
    private const decimal UnitProfit = TestSimulation.PowerUnitBaseline * TestSimulation.ProfitPerTonne;

    [Fact]
    public void A_unit_shut_down_for_a_year_earns_no_operating_profit_that_year()
    {
        Simulation simulation = TestSimulation.Build();
        Company company = simulation.FindCompany(1);

        simulation.Abatements.ShutdownForYear(simulation.FindUnit(1), 1);

        simulation.Finance.NormalOperatingProfit(company, 1).Should().Be(UnitProfit, "only the second unit ran");
        simulation.Finance.NormalOperatingProfit(company, 2).Should().Be(2 * UnitProfit, "the shutdown lasts one year");
        simulation.Finance.NormalOperatingProfit(simulation.FindCompany(3), 1).Should().Be(UnitProfit);
    }

    [Fact]
    public void The_year_close_pays_only_the_units_that_ran()
    {
        Simulation simulation = TestSimulation.Build();
        TestSimulation.Running(simulation);
        Company company = simulation.FindCompany(1);
        decimal before = company.Capital;
        simulation.Abatements.ShutdownForYear(simulation.FindUnit(1), 1);

        simulation.Finance.CloseYear(1);

        simulation.Cash.MovementsFor(company, 1, CashCategory.OperatingProfit).Should().Be(UnitProfit);
        company.Capital.Should().Be(before + UnitProfit);
    }

    [Fact]
    public void A_unit_cannot_be_shut_down_for_a_year_its_company_has_settled()
    {
        Simulation simulation = TestSimulation.Build();
        Unit unit = simulation.FindUnit(1);
        simulation.Compliance.Reconcile(unit.Company, 1);

        Action late = () => simulation.Abatements.ShutdownForYear(unit, 1);

        late.Should().Throw<InvalidOperationException>().WithMessage("*settled*");
        simulation.Abatements.IsShutDown(unit, 1).Should().BeFalse();
    }
}
