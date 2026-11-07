using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Admin #25 on the server page: the guarded reset and restart boxes. The words are checked
/// server-side; the page only reports the backup file name or why the control refused.
/// </summary>
public sealed class ServerMaintenancePageTests : AdminScreenTestContext
{
    public ServerMaintenancePageTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.ServerStatus = new ServerStatusView(
            true,
            "1.2.3",
            "Sqlite",
            null,
            0,
            0,
            [],
            new DateTimeOffset(2026, 11, 7, 8, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void The_server_page_offers_the_guarded_reset_and_restart_boxes()
    {
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-reset-word").Should().NotBeNull();
        page.Find("#server-reset-button").Should().NotBeNull();
        page.Find("#server-restart-word").Should().NotBeNull();
        page.Find("#server-restart-button").Should().NotBeNull();
    }

    [Fact]
    public void A_reset_names_the_backup_it_kept()
    {
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-reset-word").Change("RESET");
        page.Find("#server-reset-button").Click();

        Session.Actions.Should().Contain("reset:RESET");
        page.Find("#server-reset-message").TextContent.Should().Contain("carbonsim-backup-test.sqlite");
    }

    [Fact]
    public void A_wrong_reset_word_is_reported_beside_its_own_box()
    {
        Session.ResetFailure = new InvalidOperationException("Type RESET to confirm the database reset.");
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-reset-word").Change("nope");
        page.Find("#server-reset-button").Click();

        page.Find("#server-reset-message").TextContent.Should().Contain(Localizer()["ConfirmWordMismatch"].Value);
    }

    [Fact]
    public void A_reset_with_live_exercises_reports_the_state_instead()
    {
        Session.ResetFailure = new AdminBusyException(2, "The database cannot be reset while 2 live exercises are on the shelf; unload them first.");
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-reset-word").Change("RESET");
        page.Find("#server-reset-button").Click();

        page.Find("#server-reset-message").TextContent.Should().Contain("2");
    }

    [Fact]
    public void A_restart_reports_how_to_start_the_host_again()
    {
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-restart-word").Change("RESTART");
        page.Find("#server-restart-button").Click();

        Session.Actions.Should().Contain("restart:RESTART");
        page.Find("#server-restart-message").TextContent.Should().Contain(Localizer()["RestartServerAccepted"].Value);
    }

    [Fact]
    public void A_wrong_restart_word_is_reported_beside_its_own_box()
    {
        Session.RestartFailure = new InvalidOperationException("Type RESTART to confirm the server restart.");
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-restart-word").Change("nope");
        page.Find("#server-restart-button").Click();

        page.Find("#server-restart-message").TextContent.Should().Contain(Localizer()["ConfirmWordMismatch"].Value);
    }

    private IStringLocalizer<SharedStrings> Localizer() => Services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
