using System.Globalization;
using System.Security.Claims;
using CarbonSim.Data.Accounts;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Run;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Accounts;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// An exercise with two trading systems, seen through the sessions the screens call: each company
/// reads its own system's rules, books and rankings, whoever asked first.
/// </summary>
public sealed class MultipleSystemHostTests : IClassFixture<SimulationTestHost>
{
    private const decimal SouthCap = 500_000m;

    private readonly SimulationTestHost _host;

    public MultipleSystemHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task Each_player_reads_the_books_of_the_system_their_company_is_in()
    {
        Guid id = await StartTwoSystemsAsync();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);

        PlayerView north = await Player(delta.AccountId).ForPlayerAsync(id) ?? throw new InvalidOperationException("no view");
        PlayerView south = await Player(redRiver.AccountId).ForPlayerAsync(id) ?? throw new InvalidOperationException("no view");

        north.Leaderboard.Should().ContainSingle().Which.Company.Should().Be(TestRunFactory.DeltaCompany);
        south.Leaderboard.Should().ContainSingle().Which.Company.Should().Be(
            TestRunFactory.RedRiverCompany,
            "the ranking built for the first system's player is not the second system's");
        south.System.Should().NotBeEquivalentTo(north.System, "the two systems have different caps");
    }

    [Fact]
    public async Task The_console_opens_either_system()
    {
        Guid id = await StartTwoSystemsAsync();
        int southId = Registry().Run(id).Simulation.TradingSystems[1].Id;
        AdminSession console = Console();

        AdminRunDetail north = (await console.SnapshotAsync(id)).Run ?? throw new InvalidOperationException("no run");
        AdminRunDetail south = (await console.SnapshotAsync(id, southId)).Run ?? throw new InvalidOperationException("no run");

        north.Companies.Should().ContainSingle().Which.Name.Should().Be(TestRunFactory.DeltaCompany);
        south.Companies.Should().ContainSingle().Which.Name.Should().Be(TestRunFactory.RedRiverCompany);
    }

    [Fact]
    public async Task The_console_lists_the_currencies_in_use_while_a_two_system_exercise_is_live()
    {
        await StartTwoSystemsAsync();
        AdminSession console = Console();

        Func<Task> read = () => console.CurrenciesAsync();

        await read.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Changing_future_years_is_announced_with_every_systems_new_cap()
    {
        Guid id = await StartTwoSystemsAsync();

        await _host.CreateDriver().ChangeFutureYearsAsync(id, new FutureYearChange { AnnualCapReductionRate = 0.1m });

        HostedRun run = Registry().Run(id);
        string[] lines = [.. run.Chat.Select(entry => entry.Text)];

        foreach (TradingSystemScope scope in run.Simulation.Scopes)
        {
            lines.Should().Contain(line => line.Contains(Display.Tonnes(scope.Allocation.CapForYear(2)), StringComparison.Ordinal));
        }
    }

    private async Task<Guid> StartTwoSystemsAsync()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(TestRunFactory.ScenarioJson);
        DraftSystem south = draft.AddSystem("South ETS");
        south.Parameters!.Cap = SouthCap;
        draft.AssignCompany(draft.Companies.Single(company => company.Name == TestRunFactory.RedRiverCompany), south.Id!.Value);

        Guid id = Registry().Start(ScenarioLoader.LoadJson(draft.ToJson(), "two-systems"));
        await _host.CreateDriver().StartAsync(id);

        return id;
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    private PlayerSession Player(int accountId) => new(
        Registry(),
        _host.Server.Services.GetRequiredService<IServiceScopeFactory>(),
        new FixedAuthenticationStateProvider(accountId, AccountRole.Player));

    private AdminSession Console()
    {
        IServiceProvider services = _host.Server.Services;

        return new AdminSession(
            Registry(),
            _host.CreateDriver(),
            services.GetRequiredService<IServiceScopeFactory>(),
            new FixedAuthenticationStateProvider(1, AccountRole.Administrator),
            services.GetRequiredService<RegistrationPolicy>(),
            services.GetRequiredService<CarbonSimHostOptions>(),
            services.GetRequiredService<IHostEnvironment>());
    }

    private sealed class FixedAuthenticationStateProvider(int accountId, AccountRole role) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, accountId.ToString(CultureInfo.InvariantCulture)),
                    new Claim(ClaimTypes.Role, role.ToString()),
                ],
                "test"))));
    }
}
