using System.Security.Claims;
using System.Text.Json.Nodes;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The Batch E rules reached through the host the way a player reaches them: a scenario that sets
/// one shows it on the player's own session.
/// </summary>
public sealed class RemainingRulesHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public RemainingRulesHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task System_info_carries_the_offset_carry_over_limit_a_scenario_sets()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["parameters"]!["offsetCarryOverLimit"] = 0.05m;
        Guid id = Registry().Start(ScenarioLoader.LoadJson(scenario.ToJsonString(), "offset-carry-over"));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        SystemInfoView system = (await Session(delta.AccountId).ForPlayerAsync(id))!.System;

        system.OffsetCarryOverLimit.Should().Be(0.05m);
    }

    [Fact]
    public async Task System_info_carries_the_government_reserve_and_the_reserve_holds_it()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["parameters"]!["governmentReservePercent"] = 0.1m;
        Guid id = Registry().Start(ScenarioLoader.LoadJson(scenario.ToJsonString(), "government-reserve"));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        SystemInfoView system = (await Session(delta.AccountId).ForPlayerAsync(id))!.System;

        system.GovernmentReservePercent.Should().Be(0.1m);
        system.GovernmentReserve.Should().Contain(holding => holding.Held > 0m, "the withheld share sits in the reserve from the start");
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    private PlayerSession Session(int accountId) => new(
        Registry(),
        _host.Server.Services.GetRequiredService<IServiceScopeFactory>(),
        new FixedAuthenticationStateProvider(accountId));

    private sealed class FixedAuthenticationStateProvider(int accountId) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, accountId.ToString(System.Globalization.CultureInfo.InvariantCulture))],
                "test"))));
    }
}
