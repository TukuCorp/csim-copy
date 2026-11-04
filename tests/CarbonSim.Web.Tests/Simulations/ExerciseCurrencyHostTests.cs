using System.Security.Claims;
using CarbonSim.Data.Accounts;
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
/// An exercise that names its own currency (console #38) is shown in it on every screen of that run,
/// and in the lines the trainer's controls post to the room, while a run beside it on the same host
/// keeps the host's currency.
/// </summary>
public sealed class ExerciseCurrencyHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public ExerciseCurrencyHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task A_run_in_its_own_currency_is_shown_in_it_and_a_run_beside_it_keeps_the_hosts()
    {
        using CultureScope culture = new("en-US");
        string euros = TestRunFactory.ScenarioJson
            .Replace("\"seed\": 7", "\"seed\": 9381", StringComparison.Ordinal)
            .Replace("\"forwardVintageShare\": 0,", "\"forwardVintageShare\": 0, \"currencyCode\": \"EUR\", \"currencySymbol\": \"€\",", StringComparison.Ordinal);
        Guid euroRun = Registry().Start(ScenarioLoader.LoadJson(euros, "euro-run"));
        Guid plainRun = Registry().Start(TestRunFactory.BuildOther());
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(euroRun);

        PlayerView view = await Session(delta.AccountId).ForPlayerAsync(euroRun) ?? throw new InvalidOperationException("no view");
        AdminRunDetail euroDetail = (await Console().SnapshotAsync(euroRun)).Run ?? throw new InvalidOperationException("no console run");
        AdminRunDetail plainDetail = (await Console().SnapshotAsync(plainRun)).Run ?? throw new InvalidOperationException("no console run");

        view.Currency.Code.Should().Be("EUR");
        view.Currency.Money(1_000m).Should().Be("€1,000 EUR");
        euroDetail.Currency.Code.Should().Be("EUR");
        plainDetail.Currency.Should().BeSameAs(Display.Currency, "a run that names no currency is shown in the host's");

        await driver.ChangeRulesAsync(euroRun, 140m, null);

        PlayerView after = await Session(delta.AccountId).ForPlayerAsync(euroRun) ?? throw new InvalidOperationException("no view");

        after.Messages.Should().Contain(
            message => message.Text.Contains("€140.00 EUR", StringComparison.Ordinal),
            "the trainer's line names the new floor in the exercise's currency");
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    private PlayerSession Session(int accountId) => new(
        Registry(),
        _host.Server.Services.GetRequiredService<IServiceScopeFactory>(),
        new FixedAuthenticationStateProvider(accountId, AccountRole.Player));

    private AdminSession Console()
    {
        IServiceProvider services = _host.Server.Services;

        return new AdminSession(
            services.GetRequiredService<SimulationRegistry>(),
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
                    new Claim(ClaimTypes.NameIdentifier, accountId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new Claim(ClaimTypes.Role, role.ToString()),
                ],
                "test"))));
    }
}
