using System.Net;
using CarbonSim.Data.Accounts;
using CarbonSim.Web.Admin;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The server page asked for over HTTP against the real host: the database layer must not fill
/// the page's log copy with per-query chatter, and a registration PIN set while the host runs
/// must read masked like the configured one.
/// </summary>
public sealed class ServerLogPageTests : IClassFixture<FakeRosterHost>
{
    private const string Page = "/admin/server";

    private readonly FakeRosterHost _host;

    public ServerLogPageTests(FakeRosterHost host)
    {
        _host = host;
    }

    [Fact]
    public async Task The_page_shows_no_database_command_chatter()
    {
        string page = await AdministratorPageAsync("server-log-ef@example.com");

        page.Should().Contain("id=\"server-health\"");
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
            registration.SetPin(ConsolePin);

            _host.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("CarbonSim.Web.Tests.Careless")
                .LogWarning("A careless line quoting the new PIN {Pin}.", ConsolePin);

            string page = await AdministratorPageAsync("server-log-pin@example.com");

            page.Should().NotContain(ConsolePin);
            page.Should().Contain("A careless line quoting the new PIN " + ServerLogStore.Mask + ".");
        }
        finally
        {
            registration.SetPin(configured);
        }
    }

    private async Task<string> AdministratorPageAsync(string adminEmail)
    {
        PlayerAccount admin = await _host.SeedAdministratorAsync(adminEmail);
        using HttpClient client = _host.CreateClient();
        (await client.LoginAsync(admin.Email)).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage response = await client.GetAsync(Page);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return await response.Content.ReadAsStringAsync();
    }
}
