using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Compliance;

/// <summary>
/// The offset carry-over limit (audit A5; glossary: offsets carry over "subject to limitations set by
/// the Administrator"). Unset, the default, every offset a company does not surrender stays for the
/// next year, as before. Set, a company keeps at most that share of the year's obligation in offsets,
/// and the rest are forfeited at the year end, the way unbankable allowances are.
/// </summary>
public sealed class OffsetCarryOverTests
{
    private const decimal Obligation = 4_000_000m;

    private static Simulation Build(decimal? limit) =>
        TestSimulation.Build(rules: rules => rules with { OffsetCarryOverLimit = limit });

    [Fact]
    public void Unset_every_offset_left_after_the_surrender_carries_over()
    {
        Simulation simulation = Build(limit: null);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), Obligation);
        simulation.Ledger.Grant(company, Product.Offset, 900_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsSurrendered.Should().Be(400_000m, "the usage limit is 10% of the obligation");
        result.OffsetsForfeited.Should().Be(0m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(500_000m);
    }

    [Fact]
    public void Set_offsets_above_the_limit_are_forfeited_at_the_year_end()
    {
        Simulation simulation = Build(limit: 0.05m);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), Obligation);
        simulation.Ledger.Grant(company, Product.Offset, 900_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsSurrendered.Should().Be(400_000m);
        result.OffsetsForfeited.Should().Be(300_000m, "5% of a 4,000,000 t obligation may be kept, 200,000 t");
        simulation.Ledger.Available(company, Product.Offset).Should().Be(200_000m);
    }

    [Fact]
    public void Set_offsets_inside_the_limit_all_carry_over()
    {
        Simulation simulation = Build(limit: 0.05m);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), Obligation);
        simulation.Ledger.Grant(company, Product.Offset, 550_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsForfeited.Should().Be(0m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(150_000m);
    }

    [Fact]
    public void A_limit_of_zero_carries_no_offset_over()
    {
        Simulation simulation = Build(limit: 0m);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), Obligation);
        simulation.Ledger.Grant(company, Product.Offset, 450_000m);

        simulation.Compliance.Reconcile(company, 1).OffsetsForfeited.Should().Be(50_000m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(0m);
    }

    [Fact]
    public void The_plan_shows_what_would_carry_over_before_the_year_end()
    {
        Simulation simulation = Build(limit: 0.05m);
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Allowance(1), Obligation);
        simulation.Ledger.Grant(company, Product.Offset, 900_000m);

        SurrenderPlan plan = simulation.Compliance.Plan(company, 1);

        plan.OffsetsCarriedOver.Should().Be(200_000m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(900_000m, "a plan moves nothing");
    }

    [Fact]
    public void A_limit_outside_zero_to_one_is_refused()
    {
        Parameters rules = TestSimulation.Build().Rules;

        (rules with { OffsetCarryOverLimit = -0.1m }).Validate().Should().Contain(error => error.Contains("offsetCarryOverLimit", StringComparison.Ordinal));
        (rules with { OffsetCarryOverLimit = 1.5m }).Validate().Should().Contain(error => error.Contains("offsetCarryOverLimit", StringComparison.Ordinal));
        (rules with { OffsetCarryOverLimit = 0.5m }).Validate().Should().BeEmpty();
    }
}
