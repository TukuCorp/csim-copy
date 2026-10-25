using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Compliance;

/// <summary>
/// The automatic-banking switch (catalog `AutomaticAllowanceBanking`): on, the default, the year end
/// banks what a company has left up to the limit; off, a company that surrenders by hand banks only
/// the amount it set, and the rest is forfeited. AI companies keep banking for themselves.
/// </summary>
public sealed class AutomaticBankingTests
{
    private const decimal Obligation = 4_000_000m;

    private static Simulation Build(bool automaticBanking) =>
        TestSimulation.Build(automaticSurrender: false, rules: rules => rules with { AutomaticBanking = automaticBanking });

    [Fact]
    public void Off_a_manual_company_that_sets_no_bank_amount_banks_nothing()
    {
        Simulation simulation = Build(automaticBanking: false);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), 5_000_000m);
        simulation.Compliance.SetSurrender(company, 1, allowances: Obligation, offsets: 0m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.Banked.Should().Be(0m);
        result.Forfeited.Should().Be(1_000_000m);
    }

    [Fact]
    public void Off_a_manual_company_banks_the_amount_it_set()
    {
        Simulation simulation = Build(automaticBanking: false);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), 5_000_000m);
        simulation.Compliance.SetSurrender(company, 1, allowances: Obligation, offsets: 0m, bank: 400_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.Banked.Should().Be(400_000m);
        result.Forfeited.Should().Be(600_000m);
    }

    [Fact]
    public void On_a_manual_company_that_sets_no_bank_amount_banks_what_is_left()
    {
        Simulation simulation = Build(automaticBanking: true);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), 5_000_000m);
        simulation.Compliance.SetSurrender(company, 1, allowances: Obligation, offsets: 0m);

        simulation.Compliance.Reconcile(company, 1).Banked.Should().Be(1_000_000m);
    }

    [Fact]
    public void Off_an_ai_company_still_banks_for_itself()
    {
        Simulation simulation = Build(automaticBanking: false);
        Company ai = simulation.FindCompany(3);
        simulation.Ledger.Grant(ai, Product.Allowance(1), 2_500_000m);

        simulation.Compliance.Reconcile(ai, 1).Banked.Should().Be(500_000m);
    }
}
