using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Finance;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Finance;

/// <summary>
/// The unlimited-budget switch (catalog `UnlimitedBudget`, "lock interest rate at 0%"): on, no company
/// is held to its credit limit and borrowing costs nothing; off, the default, the limit and the
/// interest rate apply as they always have.
/// </summary>
public sealed class UnlimitedBudgetTests
{
    [Fact]
    public void On_a_company_may_spend_past_its_credit_limit_and_pays_no_interest()
    {
        Simulation simulation = TestSimulation.Build(capital: 1_000m, overdraftLimit: 0m, rules: rules => rules with { UnlimitedBudget = true });
        TestSimulation.Running(simulation);
        Company company = simulation.FindCompany(1);

        simulation.Cash.CanAfford(company, 5_000_000m).Should().BeTrue();
        simulation.Cash.Withdraw(company, 5_000_000m, CashCategory.AuctionPurchase, "a purchase on credit");
        company.Capital.Should().BeLessThan(0m, "the purchase was made on credit");
        simulation.Finance.CloseYear(1);

        simulation.Finance.Interest(company, 1).Should().Be(0m);
    }

    [Fact]
    public void Off_the_credit_limit_binds_and_borrowing_is_charged_interest()
    {
        Simulation simulation = TestSimulation.Build(capital: 1_000m, overdraftLimit: 10_000m);
        TestSimulation.Running(simulation);
        Company company = simulation.FindCompany(1);

        simulation.Cash.CanAfford(company, 5_000_000m).Should().BeFalse();
        simulation.Cash.CreditLimit(company).Should().Be(10_000m);
        simulation.Cash.Withdraw(company, 11_000m, CashCategory.AuctionPurchase, "a purchase on credit");
        simulation.Finance.CloseYear(1);

        simulation.Finance.Interest(company, 1).Should().Be(-700m);
    }
}
