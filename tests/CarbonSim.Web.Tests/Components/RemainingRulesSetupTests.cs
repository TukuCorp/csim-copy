using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The Batch E rules on the console's setup screen: each has a box, an empty box keeps the default,
/// and what is typed reaches the engine through the scenario file the draft writes.
/// </summary>
public sealed class RemainingRulesSetupTests : AdminScreenTestContext
{
    public RemainingRulesSetupTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = ScenarioDraft.Parse(File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json")));
    }

    private DraftParameters Parameters => Session.Draft!.Parameters;

    [Fact]
    public void The_offset_carry_over_limit_is_typed_as_a_percentage_and_empty_means_unlimited()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-offset-carry-over").Change("5");

        Parameters.OffsetCarryOverLimit.Should().Be(0.05m);

        page.Find("#setup-offset-carry-over").Change(string.Empty);

        Parameters.OffsetCarryOverLimit.Should().BeNull("an empty box carries every offset over");
    }

    [Fact]
    public void The_government_reserve_is_typed_as_a_percentage()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-government-reserve").Change("10");

        Parameters.GovernmentReservePercent.Should().Be(0.1m);
    }

    [Fact]
    public void The_draft_carries_the_batch_e_rules_through_to_the_engine()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json")));
        draft.Parameters.OffsetCarryOverLimit = 0.05m;
        draft.Parameters.GovernmentReservePercent = 0.1m;

        Simulation simulation = ScenarioLoader.LoadJson(draft.ToJson(), "draft");

        simulation.Rules.OffsetCarryOverLimit.Should().Be(0.05m);
        simulation.Rules.GovernmentReservePercent.Should().Be(0.1m);
    }
}
