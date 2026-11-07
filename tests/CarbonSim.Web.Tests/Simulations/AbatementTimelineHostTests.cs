using System.Globalization;
using System.Security.Claims;
using CarbonSim.Engine.Domain;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// A project bought through the host reaches the player's view with its phases, which is what the
/// timeline on the dashboard and the Abatement page draws.
/// </summary>
public sealed class AbatementTimelineHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public AbatementTimelineHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task A_bought_project_carries_its_phases_clipped_to_the_run()
    {
        Simulation simulation = TestRunFactory.Build();
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await _host.CreateDriver().StartAsync(id);

        await runs.ImplementAbatementAsync(id, delta.Actor, 1, 0);

        PlayerView? view = await Session(delta.AccountId).ForPlayerAsync(id);
        AbatementView project = view!.Abatements.Should().ContainSingle().Subject;

        // P1 builds for a year, costs money to run for ten and so never pays back; the run is three years.
        project.Phases.Select(phase => phase.Status).Should().Equal("Building", "Operating");
        project.Phases[0].From.Should().Be(1m);
        project.Phases[0].To.Should().Be(2m);
        project.Phases[1].From.Should().Be(2m);
        project.Phases[1].To.Should().Be(4m);
    }

    private PlayerSession Session(int accountId) => new(
        _host.Server.Services.GetRequiredService<SimulationRegistry>(),
        _host.Server.Services.GetRequiredService<IServiceScopeFactory>(),
        new FixedAuthenticationStateProvider(accountId));

    /// <summary>Signs a session in without a Blazor circuit: the account id a real cookie carries.</summary>
    private sealed class FixedAuthenticationStateProvider : AuthenticationStateProvider
    {
        private readonly ClaimsPrincipal _user;

        public FixedAuthenticationStateProvider(int accountId)
        {
            _user = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, accountId.ToString(CultureInfo.InvariantCulture))],
                authenticationType: "test"));
        }

        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(_user));
    }
}
