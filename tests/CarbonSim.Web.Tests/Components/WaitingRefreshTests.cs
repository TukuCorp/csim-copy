using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The room waits on the front door while the trainer sets the exercise up. The screen has to see
/// the exercise appear by itself: nobody in a training room knows to press reload.
/// </summary>
public sealed class WaitingRefreshTests : ScreenTestContext
{
    protected override TimeSpan? RefreshInterval => TimeSpan.FromMilliseconds(20);

    [Fact]
    public void The_front_door_shows_an_exercise_created_while_it_was_open()
    {
        IRenderedComponent<Waiting> page = RenderComponent<Waiting>();
        page.Markup.Should().NotContain("Vietnam ETS Pilot 2024");

        Session.Runs = [WaitingScreenTests.Summary()];

        page.WaitForAssertion(() => page.Markup.Should().Contain("Vietnam ETS Pilot 2024"), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void A_player_waiting_for_their_run_is_taken_to_the_dashboard_when_the_trainer_begins_it()
    {
        RunSummary pending = WaitingScreenTests.Summary();
        Session.Runs = [pending];
        Session.FrontDoor = new FrontDoorView("Lan", "Delta Power", IsAdministrator: false, pending.Id);
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();

        IRenderedComponent<Waiting> page = RenderComponent<Waiting>();
        navigation.Uri.Should().NotContain("/dashboard", "the run has not begun");

        Session.Runs = [pending with { State = "Running" }];

        page.WaitForAssertion(() => navigation.Uri.Should().EndWith(RunRoute.Screen(pending.Id, "dashboard")), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public void A_player_who_opens_the_front_door_on_a_running_game_stays_until_they_choose_to_go_in()
    {
        RunSummary running = WaitingScreenTests.Summary() with { State = "Running" };
        Session.Runs = [running];
        Session.FrontDoor = new FrontDoorView("Lan", "Delta Power", IsAdministrator: false, running.Id);
        NavigationManager navigation = Services.GetRequiredService<NavigationManager>();

        IRenderedComponent<Waiting> page = RenderComponent<Waiting>();
        int before = page.RenderCount;
        // Several refreshes go by: the screen has seen the run under way more than once.
        page.WaitForState(() => page.RenderCount > before + 2, TimeSpan.FromSeconds(30));

        navigation.Uri.Should().NotContain("/dashboard", "only the moment trading opens moves the screen");
    }
}
