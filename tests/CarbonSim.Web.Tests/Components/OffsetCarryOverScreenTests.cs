using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>The offset carry-over limit in the console's setup: tonnes, blank for no limit (the default).</summary>
public sealed class OffsetCarryOverSetupTests : AdminScreenTestContext
{
    public OffsetCarryOverSetupTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters { Years = 3, AnnualCapReductionRate = 0.03m },
            Sectors = [new DraftSector { Name = "Power", EmissionShare = 1m }],
            Companies = [new DraftCompany { Name = "Delta Power", Sector = "Power", Units = [new DraftUnit { Name = "Delta 1" }] }],
        };
    }

    [Fact]
    public void Setup_types_a_limit_in_tonnes_and_a_blank_box_leaves_it_off()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-offset-carry-over").Change("1500000");

        Session.Draft!.Parameters.OffsetCarryOverLimit.Should().Be(1_500_000m);

        page.Find("#setup-offset-carry-over").Change(string.Empty);

        Session.Draft!.Parameters.OffsetCarryOverLimit.Should().BeNull("a blank box is no limit");
    }
}

/// <summary>The same limit on the player's System info, where it appears only once it is set.</summary>
public sealed class OffsetCarryOverSystemInfoTests : ScreenTestContext
{
    [Fact]
    public void System_info_shows_the_limit_only_when_one_is_set()
    {
        View = PlayerViewFixture.Sample(SimulationId);

        RenderComponent<SystemInfo>(parameters => parameters
                .AddCascadingValue(Snapshot)
                .Add(component => component.SimulationId, SimulationId))
            .Markup.Should().NotContain("Offsets a company may carry over");

        View = PlayerViewFixture.Sample(SimulationId) with
        {
            System = PlayerViewFixture.Sample(SimulationId).System with { OffsetCarryOverLimit = 1_000_000m },
        };

        IRenderedComponent<SystemInfo> page = RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Markup.Should().Contain("Offsets a company may carry over");
        page.Markup.Should().Contain("1,000,000");
    }
}
