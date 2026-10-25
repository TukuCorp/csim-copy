using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The original's general setup asks for the number of years, the year's length, the auctions per
/// year and the share of the year auctions are open, and says what gap that leaves between
/// auctions (catalog `NumberOfYears`, `DurationOfYear_mins`, `AuctionOpenDurationPercentage`,
/// `IntervalTimeBetweenAuctions_mins`). The scenario file keeps the window in minutes; the share is
/// what the trainer types, and the minutes follow it.
/// </summary>
public sealed class SetupScheduleTests : AdminScreenTestContext
{
    public SetupScheduleTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters
            {
                Years = 3,
                AuctionsPerYear = 4,
                YearLengthMinutes = 20m,
                AuctionDurationMinutes = 3m,
            },
        };
    }

    [Fact]
    public void The_years_box_is_labelled_as_a_count_and_no_unit_is_written_outside_the_resources()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.FindAll("label").Should().Contain(label =>
            label.GetAttribute("for") == "setup-years" && label.TextContent.Trim() == Strings["NumberOfYears"].Value);
        page.FindAll("label").Should().Contain(label =>
            label.GetAttribute("for") == "setup-year-length" && label.TextContent.Trim() == Strings["DurationOfYear_mins"].Value);
        page.Markup.Should().NotContain("(min)", "the unit is part of the label's own wording");
    }

    [Fact]
    public void The_auction_window_is_set_as_a_share_of_the_year_and_the_gap_between_auctions_is_shown()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        // Four 3-minute windows in a 20-minute year: open 60% of the year, 2 minutes between auctions.
        page.Find("#setup-auction-share").GetAttribute("value").Should().Be("60%");
        page.Find("#setup-auction-gap").TextContent.Should().Contain("2");
        page.FindAll("#setup-auction-length").Should().BeEmpty("the window is entered as a share, not in minutes");

        page.Find("#setup-auction-share").Change("40");

        Session.Draft!.Parameters.AuctionDurationMinutes.Should().Be(2m, "40% of a 20-minute year over four auctions");
        page.Find("#setup-auction-gap").TextContent.Should().Contain("3");
    }

    [Fact]
    public void A_longer_year_keeps_the_share_and_stretches_the_window()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-year-length").Change("40");

        Session.Draft!.Parameters.AuctionDurationMinutes.Should().Be(6m, "still 60% of the year, now of 40 minutes");
        page.Find("#setup-auction-share").GetAttribute("value").Should().Be("60%");

        page.Find("#setup-auctions").Change("2");

        Session.Draft.Parameters.AuctionDurationMinutes.Should().Be(12m, "two windows share the same 60%");
        page.Find("#setup-auction-gap").TextContent.Should().Contain("8");
    }

    private IStringLocalizer<SharedStrings> Strings => Services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
