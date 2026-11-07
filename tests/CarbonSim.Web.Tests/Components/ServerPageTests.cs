using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The server page (admin #25): a read-only console page with the host's health, version,
/// database size, recent log lines and run count. A player never reaches it.
/// </summary>
public sealed class ServerPageTests : AdminScreenTestContext
{
    public ServerPageTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.ServerStatus = new ServerStatusView(
            Healthy: true,
            Version: "1.2.3+githash",
            DatabaseProvider: "Sqlite",
            DatabaseSizeBytes: 1_048_576L,
            LiveRuns: 2,
            SavedRuns: 1,
            RecentLogs: ["Server started", "Year 1 began"],
            CheckedAt: new DateTimeOffset(2026, 11, 7, 8, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void An_administrator_sees_health_version_database_logs_and_run_counts()
    {
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Markup.Should().Contain("1.2.3+githash");
        page.Markup.Should().Contain("2");
        page.Find("#server-database-size").TextContent.Should().Contain("1");
        page.Markup.Should().Contain("Server started");
        page.Markup.Should().Contain("Year 1 began");
    }

    [Fact]
    public void A_player_is_turned_away()
    {
        Snapshot = AdminSnapshot.Denied("mere-player@example.com");

        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Markup.Should().Contain(Services.GetRequiredService<IStringLocalizer<SharedStrings>>()["AdminAccessDenied"].Value);
        page.FindAll("#server-database-size").Should().BeEmpty("no server detail leaks to a player");
    }

    [Fact]
    public void The_page_offers_the_database_download_and_the_guarded_reset_and_restart()
    {
        IRenderedComponent<AdminServer> page = RenderComponent<AdminServer>(parameters => parameters
            .AddCascadingValue(Snapshot));

        page.Find("#server-download-database").GetAttribute("href").Should().Be("/api/admin/database");
        page.Markup.Should().Contain(
            Services.GetRequiredService<IStringLocalizer<SharedStrings>>()["DownloadDatabaseHint"].Value,
            "the one line saying restart and reset below are guarded");
        page.Find("#server-reset-button").Should().NotBeNull();
        page.Find("#server-restart-button").Should().NotBeNull();
    }
}
