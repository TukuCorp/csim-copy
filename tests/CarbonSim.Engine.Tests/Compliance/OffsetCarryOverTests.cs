using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Compliance;

/// <summary>
/// The administrator's ceiling on the offsets a company carries out of a year (glossary, "Offsets":
/// they carry over "subject to limitations set by the Administrator"). The sources never say what the
/// limitation is; the conventional reading taken here is a volume a company may keep at the year end,
/// with the excess cancelled for good, which is how a regulator caps a bank of credits it no longer
/// stands behind.
/// </summary>
public sealed class OffsetCarryOverTests
{
    private static readonly Product Vintage1 = Product.Allowance(1);

    [Fact]
    public void Without_a_setting_every_offset_carries_over()
    {
        Simulation simulation = TestSimulation.Build();
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Offset, 3_000_000m);
        simulation.Ledger.Grant(company, Vintage1, 4_000_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsSurrendered.Should().Be(400_000m, "the offset usage limit is still 10%");
        result.OffsetsForfeited.Should().Be(0m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(2_600_000m);
    }

    [Fact]
    public void Offsets_above_the_carry_over_limit_are_cancelled_at_the_year_end()
    {
        Simulation simulation = TestSimulation.Build(rules: parameters => parameters with { OffsetCarryOverLimit = 1_000_000m });
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Offset, 3_000_000m);
        simulation.Ledger.Grant(company, Vintage1, 4_000_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsForfeited.Should().Be(1_600_000m, "2.6 Mt is left after the surrender and only 1 Mt may be kept");
        simulation.Ledger.Available(company, Product.Offset).Should().Be(1_000_000m);
    }

    [Fact]
    public void A_holding_below_the_limit_carries_over_whole()
    {
        Simulation simulation = TestSimulation.Build(rules: parameters => parameters with { OffsetCarryOverLimit = 5_000_000m });
        Company company = simulation.FindCompany(1);
        simulation.Ledger.Grant(company, Product.Offset, 3_000_000m);
        simulation.Ledger.Grant(company, Vintage1, 4_000_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        result.OffsetsForfeited.Should().Be(0m);
        simulation.Ledger.Available(company, Product.Offset).Should().Be(2_600_000m);
    }

    [Fact]
    public void The_limit_applies_to_an_ai_company_the_same_way()
    {
        Simulation simulation = TestSimulation.Build(rules: parameters => parameters with { OffsetCarryOverLimit = 500_000m });
        Company company = simulation.FindCompany(3);
        simulation.Ledger.Grant(company, Product.Offset, 1_000_000m);
        simulation.Ledger.Grant(company, Vintage1, 2_000_000m);

        CompanyCompliance result = simulation.Compliance.Reconcile(company, 1);

        simulation.Ledger.Available(company, Product.Offset).Should().Be(500_000m);
        result.OffsetsForfeited.Should().Be(300_000m, "it surrendered 200 kt of its 1 Mt under the 10% limit");
    }

    [Fact]
    public void A_scenario_names_the_limit_and_a_save_keeps_it()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"))
                .Replace(
                    "\"forwardVintageShare\":",
                    "\"offsetCarryOverLimit\": 500000, \"forwardVintageShare\":",
                    StringComparison.Ordinal),
            "offset-carry-over");
        SimulationRun run = SimulationRun.Create(simulation, new TestTimeProvider());

        Simulation restored = SimulationSnapshots.Restore(
            SimulationSnapshots.Capture(simulation, run.Clock, run.Exchange, run.Otc, run.Auctions),
            new TestTimeProvider()).Simulation;

        simulation.Rules.OffsetCarryOverLimit.Should().Be(500_000m);
        restored.Rules.OffsetCarryOverLimit.Should().Be(500_000m);
    }

    [Fact]
    public void A_negative_limit_is_refused()
    {
        Action load = () => ScenarioLoader.LoadJson(
            File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json"))
                .Replace(
                    "\"forwardVintageShare\":",
                    "\"offsetCarryOverLimit\": -1, \"forwardVintageShare\":",
                    StringComparison.Ordinal),
            "offset-carry-over-negative");

        load.Should().Throw<ScenarioLoadException>()
            .Which.Errors.Should().Contain(error => error.Contains("offsetCarryOverLimit", StringComparison.Ordinal));
    }
}
