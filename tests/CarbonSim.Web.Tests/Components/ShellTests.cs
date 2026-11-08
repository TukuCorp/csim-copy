using Bunit;
using CarbonSim.Web;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Components;

/// <summary>The shell around every screen: the top bar, the progress strip and the left nav.</summary>
public sealed class ShellTests : ScreenTestContext
{
    public ShellTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void The_layout_shows_the_top_bar_the_progress_strip_and_the_nav_for_a_run()
    {
        Navigate($"/run/{SimulationId:D}/dashboard");

        IRenderedComponent<MainLayout> layout = RenderComponent<MainLayout>(parameters => parameters
            .Add(component => component.Body, (RenderFragment)(_ => { })));

        layout.Markup.Should().Contain(PlayerViewFixture.CompanyName);
        layout.Markup.Should().Contain("Simulation progress");
        layout.Markup.Should().Contain("Section progress");
        layout.Markup.Should().Contain("Allowance auction");
        layout.FindAll("nav.nav a").Should().HaveCount(12, "the eleven run screens plus the glossary");
    }

    [Fact]
    public void The_run_footer_names_the_build_the_run_and_its_seed()
    {
        Navigate($"/run/{SimulationId:D}/dashboard");

        IRenderedComponent<MainLayout> layout = RenderComponent<MainLayout>(parameters => parameters
            .Add(component => component.Body, (RenderFragment)(_ => { })));

        // Everything a bug report needs to find and replay the run: which build, which run, which seed.
        string stamp = layout.Find("footer.stamp").TextContent;
        stamp.Should().Contain(BuildInfo.Version);
        stamp.Should().Contain(SimulationId.ToString("D")[..8]);
        stamp.Should().Contain(View.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void The_layout_leaves_a_page_without_a_run_to_itself()
    {
        Navigate("/");

        IRenderedComponent<MainLayout> layout = RenderComponent<MainLayout>(parameters => parameters
            .Add(component => component.Body, (RenderFragment)(builder => builder.AddMarkupContent(0, "<p>plain</p>"))));

        layout.Markup.Should().Contain("plain");
        layout.FindAll("nav.nav").Should().BeEmpty();
    }

    [Fact]
    public void The_plain_layout_carries_the_language_switch()
    {
        Navigate("/");

        IRenderedComponent<MainLayout> layout = RenderComponent<MainLayout>(parameters =>
            parameters.Add(component => component.Body, (RenderFragment)(builder => builder.AddMarkupContent(0, "<p>plain</p>"))));

        layout.FindAll(".lang a").Should().HaveCount(2, "the waiting screen offers English and Tiếng Việt");
        layout.Find("a[lang='vi']").TextContent.Should().Contain("Tiếng Việt");
    }

    [Fact]
    public void The_top_bar_shows_the_company_and_the_quote()
    {
        IRenderedComponent<TopBar> bar = RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot));

        bar.Markup.Should().Contain(PlayerViewFixture.CompanyName);
        bar.Markup.Should().Contain("Best offer");
        bar.Markup.Should().Contain("Last trade");
        bar.Markup.Should().Contain("Best bid");
        bar.Markup.Should().Contain("Net revenue this year");
        bar.Markup.Should().Contain("112.00");
    }

    [Fact]
    public void Markets_the_trainer_has_not_opened_are_left_out_of_the_menu_and_say_so_when_visited()
    {
        // The spec's switches: exchange access, OTC access, leaderboard visible to players or not.
        View = View with { System = View.System with { ExchangeAccess = false, OtcAccess = false, LeaderboardVisible = false } };

        IRenderedComponent<NavMenu> nav = RenderComponent<NavMenu>(parameters => parameters.AddCascadingValue(Snapshot));
        IRenderedComponent<Exchange> exchange = RenderComponent<Exchange>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        nav.FindAll("a").Select(link => link.GetAttribute("href")).Should()
            .NotContain(href => href!.EndsWith("/exchange", StringComparison.Ordinal) || href.EndsWith("/otc", StringComparison.Ordinal) || href.EndsWith("/leaderboard", StringComparison.Ordinal));
        exchange.Find(".market-closed").TextContent.Should().Contain("not open in this exercise");
    }

    [Fact]
    public void The_top_bar_shows_the_virtual_date_a_quarter_of_the_year_in()
    {
        // The original's calendar runs from January 1 and turns to April 1 as the second quarter opens.
        // The culture is pinned: the day's format comes from it, and a host without en-US data (Linux
        // under the invariant culture) writes "April 01".
        using CultureScope culture = new("en-US");
        View = View with { Year = 1, TimeLeftInYear = View.System.YearLength * 0.75 };

        IRenderedComponent<TopBar> bar = RenderComponent<TopBar>(parameters => parameters.AddCascadingValue(Snapshot));

        bar.Find(".virtual-date").TextContent.Should().Contain("April 1").And.Contain("Year 1");
    }

    [Fact]
    public void The_progress_strip_counts_down_and_flags_a_paused_clock()
    {
        IRenderedComponent<ProgressStrip> strip = RenderComponent<ProgressStrip>(parameters => parameters.AddCascadingValue(Snapshot));

        strip.Markup.Should().Contain("Allowance auction ends in 3m 00s");
        strip.Markup.Should().Contain("Auction 2");

        View = Paused(View);
        Session.View = View;

        IRenderedComponent<ProgressStrip> paused = RenderComponent<ProgressStrip>(parameters => parameters.AddCascadingValue(Snapshot));

        paused.Markup.Should().Contain("PAUSED");
    }

    [Fact]
    public void The_rules_panel_spells_out_the_parameters()
    {
        IRenderedComponent<RulesPanel> rules = RenderComponent<RulesPanel>(parameters => parameters.Add(component => component.View, View));

        rules.Markup.Should().Contain("Compliance cost calculator");
        rules.Markup.Should().Contain("Auction floor price");
    }

    [Theory]
    [InlineData("/run/4f8b1c2e-9a3d-4f6b-8c1e-2b5a7d9f0e31/auction", "4f8b1c2e-9a3d-4f6b-8c1e-2b5a7d9f0e31")]
    [InlineData("http://localhost/run/4f8b1c2e-9a3d-4f6b-8c1e-2b5a7d9f0e31/otc", "4f8b1c2e-9a3d-4f6b-8c1e-2b5a7d9f0e31")]
    [InlineData("/", null)]
    [InlineData("/sign-in", null)]
    public void The_run_route_reads_the_simulation_out_of_the_address(string address, string? expected)
    {
        Guid? id = RunRoute.SimulationId(address);

        if (expected is null)
        {
            id.Should().BeNull();
        }
        else
        {
            id.Should().Be(Guid.Parse(expected));
        }
    }

    private void Navigate(string address)
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo(address);
    }

    private static PlayerView Paused(PlayerView view) => view with { State = "Paused", AuctionOpen = false };
}
