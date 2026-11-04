using System.Net;
using System.Text.RegularExpressions;
using CarbonSim.Web.Admin;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The console's server page, asked for over HTTP against the real host: who may see it at all, what
/// it tells an administrator, and the secrets it must never show even though the host holds them.
/// </summary>
public sealed partial class ServerPageTests : IClassFixture<ServerPageHost>
{
    private const string Page = "/admin/server";

    private readonly ServerPageHost _host;

    public ServerPageTests(ServerPageHost host)
    {
        _host = host;
    }

    [Fact]
    public async Task An_anonymous_visitor_is_sent_to_sign_in_and_sees_nothing_of_the_server()
    {
        using HttpClient client = Client();

        HttpResponseMessage response = await client.GetAsync(Page);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.AbsolutePath.Should().Be("/sign-in");
        (await response.Content.ReadAsStringAsync()).Should().NotContain("server-health");
    }

    [Fact]
    public async Task A_player_is_turned_away_and_sees_nothing_of_the_server()
    {
        using HttpClient client = Client();
        (await client.RegisterAsync("server-page-player@example.com", FakeRosterHost.CementCompany, _host.RegistrationPin))
            .StatusCode
            .Should()
            .Be(HttpStatusCode.Created);
        (await client.LoginAsync("server-page-player@example.com")).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage response = await client.GetAsync(Page);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        response.Headers.Location!.AbsolutePath.Should().Be("/access-denied");
        (await response.Content.ReadAsStringAsync()).Should().NotContain("server-health");
    }

    [Fact]
    public async Task The_administrator_sees_health_version_database_size_and_recent_log_lines()
    {
        string page = await AdministratorPageAsync();

        page.Should().Contain("id=\"server-health\"");
        Text(page, "server-database-reachable").Should().Be("Yes");
        Text(page, "server-version").Should().Be(BuildInfo.Version);
        Text(page, "server-runtime").Should().Contain(".NET");
        Text(page, "server-database-provider").Should().Be("Sqlite");
        Text(page, "server-database-size").Should().MatchRegex(@"^\d[\d.,]* (B|KB|MB|GB)$");

        // The bootstrap administrator is created at boot, and the host says so in its log.
        page.Should().Contain($"Created the administrator account {ServerPageHost.AdminEmail}.");

        // The database layer logs every command at information level; kept, they would push the
        // host's own lines off the page within seconds.
        page.Should().NotContain("Executed DbCommand");
    }

    [Fact]
    public async Task A_registration_pin_the_administrator_sets_while_the_host_runs_is_masked_too()
    {
        const string ConsolePin = "pin-set-from-the-console-55";
        RegistrationPolicy registration = _host.Services.GetRequiredService<RegistrationPolicy>();
        string configured = registration.Pin;

        try
        {
            // Where the console's registration form lands (AdminSession.SetRegistrationAsync).
            registration.SetPin(ConsolePin);

            _host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("CarbonSim.Web.Tests.Careless")
                .LogWarning("A careless line quoting the new PIN {Pin}.", ConsolePin);

            string page = await AdministratorPageAsync();

            page.Should().NotContain(ConsolePin);
            page.Should().Contain($"A careless line quoting the new PIN {RecentLog.Mask}.");
        }
        finally
        {
            registration.SetPin(configured);
        }
    }

    [Fact]
    public async Task The_reader_answers_nothing_outside_an_administrators_request()
    {
        using IServiceScope scope = _host.Services.CreateScope();

        // No request and no circuit: nobody is signed in, so there is nobody to answer.
        ServerStatusView? status = await scope.ServiceProvider.GetRequiredService<ServerStatusReader>().ReadAsync();

        status.Should().BeNull();
    }

    [Fact]
    public async Task The_page_never_shows_a_reset_code_the_registration_pin_the_admin_password_or_the_connection_string()
    {
        using (HttpClient player = Client())
        {
            (await player.RegisterAsync("server-page-reset@example.com", FakeRosterHost.SteelCompany, _host.RegistrationPin))
                .StatusCode
                .Should()
                .Be(HttpStatusCode.Created);
            (await player.RequestPasswordResetAsync("server-page-reset@example.com")).StatusCode
                .Should()
                .Be(HttpStatusCode.Accepted);
        }

        // The host has no mail transport here, so the code went to its log - which is the point.
        string mail = _host.Captured.Messages
            .Last(message => message.Contains("server-page-reset@example.com", StringComparison.Ordinal)
                && message.Contains("No email transport", StringComparison.Ordinal));
        string code = SixDigits().Match(mail).Groups[1].Value;
        code.Should().NotBeEmpty("the logged mail carries the reset code");

        // Something in the host quoting a configured secret on its own account.
        ILogger logger = _host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("CarbonSim.Web.Tests.Careless");
        logger.LogWarning(
            "A careless line quoting {Pin}, {Password} and {Connection}.",
            _host.RegistrationPin,
            ServerPageHost.AdminPassword,
            $"Data Source={_host.DatabasePath}");

        string page = await AdministratorPageAsync();
        string visible = Visible(page);

        visible.Should().NotContain(code);
        page.Should().NotContain(_host.RegistrationPin);
        page.Should().NotContain(ServerPageHost.AdminPassword);
        page.Should().NotContain(_host.DatabasePath);
        page.Should().NotContain("Data Source=");

        // The lines are there, with what they carried taken out: the mail withheld, the rest masked.
        page.Should().Contain("data-withheld=\"true\"");
        page.Should().Contain($"A careless line quoting {RecentLog.Mask}, {RecentLog.Mask} and {RecentLog.Mask}.");
    }

    private HttpClient Client() => _host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<string> AdministratorPageAsync()
    {
        using HttpClient client = Client();
        (await client.LoginAsync(ServerPageHost.AdminEmail, ServerPageHost.AdminPassword)).StatusCode
            .Should()
            .Be(HttpStatusCode.OK);

        HttpResponseMessage response = await client.GetAsync(Page);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>The text of the element with this id, decoded.</summary>
    private static string Text(string page, string id)
    {
        Match match = Regex.Match(page, $"id=\"{id}\"[^>]*>(?<text>[^<]*)<");
        match.Success.Should().BeTrue($"the page has an element '{id}'");

        return WebUtility.HtmlDecode(match.Groups["text"].Value).Trim();
    }

    /// <summary>
    /// What a person can read: the page without Blazor's comment markers, whose opaque state could
    /// contain six digits in a row by chance.
    /// </summary>
    private static string Visible(string page) => WebUtility.HtmlDecode(Comments().Replace(page, string.Empty));

    [GeneratedRegex(@"\b(\d{6})\b", RegexOptions.CultureInvariant)]
    private static partial Regex SixDigits();

    [GeneratedRegex("<!--.*?-->", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex Comments();
}

/// <summary>
/// A host that logs its mail (so a reset code reaches the log) and bootstraps an administrator from
/// configuration with a password of its own, which the server page must never repeat.
/// </summary>
public sealed class ServerPageHost : FakeRosterHost
{
    public const string AdminEmail = "server-admin@example.com";

    public const string AdminPassword = "server-page-admin-password-91";

    public CapturingLoggerProvider Captured { get; } = new();

    public override string RegistrationPin => "server-page-registration-pin";

    public override string EmailSenderName => CarbonSimHostOptions.LogEmailSender;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        base.ConfigureWebHost(builder);

        builder.UseSetting($"{CarbonSimHostOptions.SectionName}:AdminEmail", AdminEmail);
        builder.UseSetting($"{CarbonSimHostOptions.SectionName}:AdminPassword", AdminPassword);
    }

    protected override void ConfigureHostServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        base.ConfigureHostServices(services);

        services.AddLogging(logging => logging.AddProvider(Captured));
    }
}
