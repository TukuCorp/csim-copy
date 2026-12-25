using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using CarbonSim.Data.Accounts;
using CarbonSim.Data.Persistence;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Simulations;
using CarbonSim.Web.Tests.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// Admin #25 (restart and reset), guarded and admin only: a player and an anonymous caller are
/// refused for both, a wrong confirmation word changes nothing, and a reset with a live exercise
/// on the shelf is refused with the state reported instead.
/// </summary>
public sealed class ServerMaintenanceRefusalTests : IClassFixture<FakeRosterHost>, IAsyncLifetime
{
    private readonly FakeRosterHost _host;
    private Guid _runId;

    public ServerMaintenanceRefusalTests(FakeRosterHost host)
    {
        _host = host;
    }

    public Task InitializeAsync()
    {
        SimulationRegistry runs = _host.Services.GetRequiredService<SimulationRegistry>();
        _runId = runs.Start(TestRunFactory.Build());

        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task A_player_is_turned_away_from_a_reset()
    {
        using HttpClient client = await PlayerClientAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/database/reset", new { ConfirmWord = "RESET" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Nobody_who_is_not_signed_in_can_reset()
    {
        using HttpClient client = _host.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/database/reset", new { ConfirmWord = "RESET" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_player_is_turned_away_from_a_restart()
    {
        using HttpClient client = await PlayerClientAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/server/restart", new { ConfirmWord = "RESTART" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Nobody_who_is_not_signed_in_can_restart()
    {
        using HttpClient client = _host.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/server/restart", new { ConfirmWord = "RESTART" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_wrong_reset_word_is_refused_and_changes_nothing()
    {
        PlayerAccount admin = await _host.SeedAdministratorAsync("admin-reset-word@example.com");
        using HttpClient client = _host.CreateClient();
        (await client.LoginAsync(admin.Email)).StatusCode.Should().Be(HttpStatusCode.OK);
        int savedBefore = await SavedCountAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/database/reset", new { ConfirmWord = "reset" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SavedCountAsync()).Should().Be(savedBefore);
    }

    [Fact]
    public async Task A_wrong_restart_word_is_refused()
    {
        PlayerAccount admin = await _host.SeedAdministratorAsync("admin-restart-word@example.com");
        using HttpClient client = _host.CreateClient();
        (await client.LoginAsync(admin.Email)).StatusCode.Should().Be(HttpStatusCode.OK);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/server/restart", new { ConfirmWord = "restart" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task A_reset_with_a_live_exercise_is_refused_and_changes_nothing()
    {
        PlayerAccount admin = await _host.SeedAdministratorAsync("admin-reset-live@example.com");
        using HttpClient client = _host.CreateClient();
        (await client.LoginAsync(admin.Email)).StatusCode.Should().Be(HttpStatusCode.OK);
        int savedBefore = await SavedCountAsync();
        _ = _runId;

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/database/reset", new { ConfirmWord = "RESET" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("live");
        (await SavedCountAsync()).Should().Be(savedBefore);
    }

    private async Task<HttpClient> PlayerClientAsync()
    {
        HttpClient client = _host.CreateClient();
        (await client.RegisterAsync("player-reset@example.com", FakeRosterHost.PowerCompany, _host.RegistrationPin))
            .StatusCode
            .Should()
            .BeOneOf(HttpStatusCode.Created, HttpStatusCode.Conflict);
        (await client.LoginAsync("player-reset@example.com")).StatusCode.Should().Be(HttpStatusCode.OK);

        return client;
    }

    private async Task<int> SavedCountAsync()
    {
        using IServiceScope scope = _host.Services.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<ISimulationRepository>().ListAsync()).Count;
    }
}

/// <summary>
/// A reset with the right word and no live exercise: a consistent backup is taken first into the
/// app data folder, every saved exercise is deleted, and the runs list is empty afterwards.
/// </summary>
public sealed class ServerMaintenanceResetTests : IDisposable
{
    private readonly FakeRosterHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task A_reset_takes_a_backup_first_and_leaves_the_runs_list_empty()
    {
        PlayerAccount admin = await _host.SeedAdministratorAsync("admin-reset@example.com");
        using HttpClient client = _host.CreateClient();
        (await client.LoginAsync(admin.Email)).StatusCode.Should().Be(HttpStatusCode.OK);

        SimulationClockService driver = _host.Services.GetRequiredService<SimulationClockService>();
        string json = TestRunFactory.ScenarioJson.Replace("\"seed\": 7", "\"seed\": 7101", StringComparison.Ordinal);
        Guid created = await driver.CreateRunAsync(json, "reset-check");
        SimulationRegistry registry = _host.Services.GetRequiredService<SimulationRegistry>();
        registry.Remove(created).Should().BeTrue("the created run unloads");
        // The host boots with its demo exercise on the shelf; a trainer unloads everything first.
        foreach (Guid live in registry.Ids.ToArray())
        {
            registry.Remove(live);
        }
        registry.Ids.Should().BeEmpty();
        (await SavedCountAsync()).Should().Be(1);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/admin/database/reset", new { ConfirmWord = "RESET" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        string body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("backupFile");

        IHostEnvironment environment = _host.Services.GetRequiredService<IHostEnvironment>();
        string backupDir = Path.Combine(environment.ContentRootPath, "App_Data", "backups");
        try
        {
            Directory.GetFiles(backupDir, "*.sqlite").Should().ContainSingle("the reset backs up first");
            (await SavedCountAsync()).Should().Be(0, "every saved exercise is deleted");

            HttpResponseMessage runs = await client.GetAsync("/api/admin/runs");
            runs.StatusCode.Should().Be(HttpStatusCode.OK);
            (await runs.Content.ReadAsStringAsync()).Should().NotContain("Hub test run");
        }
        finally
        {
            if (Directory.Exists(backupDir))
            {
                foreach (string file in Directory.GetFiles(backupDir, "*.sqlite"))
                {
                    File.Delete(file);
                }
            }
        }
    }

    private async Task<int> SavedCountAsync()
    {
        using IServiceScope scope = _host.Services.CreateScope();

        return (await scope.ServiceProvider.GetRequiredService<ISimulationRepository>().ListAsync()).Count;
    }
}

/// <summary>
/// A restart with the right word stops the host: the session calls StopApplication on the
/// lifetime it is handed, so the endpoint can defer it until after the response is sent.
/// </summary>
public sealed class ServerRestartSessionTests
{
    [Fact]
    public async Task The_right_word_stops_the_host()
    {
        AdminSession session = Session(asAdministrator: true);
        FakeLifetime lifetime = new();

        await session.RequestRestartAsync("RESTART", lifetime);

        lifetime.StopCalls.Should().Be(1);
    }

    [Fact]
    public async Task A_wrong_word_never_stops_the_host()
    {
        AdminSession session = Session(asAdministrator: true);
        FakeLifetime lifetime = new();

        Func<Task> restart = () => session.RequestRestartAsync("restart", lifetime);

        await restart.Should().ThrowAsync<InvalidOperationException>();
        lifetime.StopCalls.Should().Be(0);
    }

    [Fact]
    public async Task A_player_never_stops_the_host()
    {
        AdminSession session = Session(asAdministrator: false);
        FakeLifetime lifetime = new();

        Func<Task> restart = () => session.RequestRestartAsync("RESTART", lifetime);

        await restart.Should().ThrowAsync<UnauthorizedAccessException>();
        lifetime.StopCalls.Should().Be(0);
    }

    [Theory]
    [InlineData("Sqlite", "Data Source={0}")]
    [InlineData("sqlite", "Data Source={0}")]
    [InlineData("Sqlite", "Data Source={0};Cache=Shared")]
    public void The_database_size_is_read_however_the_host_writes_its_settings(string provider, string connection)
    {
        string path = Path.GetTempFileName();

        try
        {
            File.WriteAllBytes(path, new byte[2048]);

            AdminSession.DatabaseSizeBytes(new CarbonSim.Web.CarbonSimHostOptions
            {
                Provider = provider,
                ConnectionString = string.Format(System.Globalization.CultureInfo.InvariantCulture, connection, path),
            }).Should().Be(2048);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static AdminSession Session(bool asAdministrator)
    {
        ServiceCollection services = [];
        ServiceProvider provider = services.BuildServiceProvider();
        CarbonSim.Web.CarbonSimHostOptions options = new();
        TestHostEnvironment environment = new(Path.GetTempPath());

        return new AdminSession(
            new SimulationRegistry(TimeProvider.System, new FakeHubContext(), new AccountCompanyResolver(provider.GetRequiredService<IServiceScopeFactory>())),
            new SimulationClockService(provider, new SimulationDriverOptions { PollInterval = Timeout.InfiniteTimeSpan }, NullLogger<SimulationClockService>.Instance),
            provider.GetRequiredService<IServiceScopeFactory>(),
            new StubAuthenticationStateProvider(Principal(asAdministrator)),
            new RegistrationPolicy(options),
            options,
            environment);
    }

    private static ClaimsPrincipal Principal(bool asAdministrator) =>
        asAdministrator
            ? new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "test-admin"), new Claim(ClaimTypes.Role, nameof(AccountRole.Administrator))],
                authenticationType: "test"))
            : new ClaimsPrincipal(new ClaimsIdentity());

    private sealed class StubAuthenticationStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class FakeLifetime : IHostApplicationLifetime
    {
        public int StopCalls { get; private set; }

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => CancellationToken.None;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication() => StopCalls++;
    }

    private sealed class FakeHubContext : Microsoft.AspNetCore.SignalR.IHubContext<SimulationHub, ISimulationClient>
    {
        public Microsoft.AspNetCore.SignalR.IHubClients<ISimulationClient> Clients => throw new NotImplementedException();

        public Microsoft.AspNetCore.SignalR.IGroupManager Groups => throw new NotImplementedException();
    }
}
