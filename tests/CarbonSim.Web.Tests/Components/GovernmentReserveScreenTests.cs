using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>The share withheld for the government reserve: a setup box, a System info line and a report row.</summary>
public sealed class GovernmentReserveSetupTests : AdminScreenTestContext
{
    public GovernmentReserveSetupTests()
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
    public void Setup_types_the_share_withheld_as_a_percentage()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-reserve-withheld").Change("10");

        Session.Draft!.Parameters.GovernmentReservePercent.Should().Be(0.10m);
    }
}

/// <summary>The same share on the player's screens: the parameter and the tonnes it took out of the schedule.</summary>
public sealed class GovernmentReserveSystemInfoTests : ScreenTestContext
{
    [Fact]
    public void System_info_shows_the_share_and_the_report_row_when_the_reserve_is_used()
    {
        View = PlayerViewFixture.Sample(SimulationId);

        RenderComponent<SystemInfo>(parameters => parameters
                .AddCascadingValue(Snapshot)
                .Add(component => component.SimulationId, SimulationId))
            .Markup.Should().NotContain("Allowances withheld for the reserve");

        View = PlayerViewFixture.Sample(SimulationId) with
        {
            System = PlayerViewFixture.Sample(SimulationId).System with
            {
                GovernmentReservePercent = 0.10m,
                ReserveWithheldThisYear = 35_585_000m,
                ReserveWithheldToDate = 35_585_000m,
            },
        };

        IRenderedComponent<SystemInfo> page = RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Markup.Should().Contain("Share of each year's volume withheld from auction");
        page.Markup.Should().Contain("Allowances withheld for the reserve");
        page.Markup.Should().Contain("35,585,000");
    }
}
