using System.Globalization;
using System.Security.Claims;
using System.Text.Json.Nodes;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The rules the engine already plays, reached from a player's own session: a bank amount set with
/// the surrender, a unit shut down for the year, and an OTC picker that offers people only.
/// </summary>
public sealed class PlayerRuleVerbsTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public PlayerRuleVerbsTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task A_bank_amount_set_with_the_surrender_reaches_the_plan_the_screen_reads()
    {
        Guid id = Registry().Start(Build(automaticSurrender: false, redRiverIsAi: false));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        await Registry().SetMySurrenderAsync(id, delta.Actor, 0m, 0m, bank: 0m);

        SurrenderView view = (await Session(delta.AccountId).ForPlayerAsync(id))!.Surrender!;

        view.Bank.Should().Be(0m);
        view.Banked.Should().Be(0m, "a bank amount of zero keeps nothing of what is left");
    }

    [Fact]
    public async Task A_player_shuts_their_own_unit_down_for_the_year_and_not_another_companys()
    {
        Guid id = Registry().Start(Build(automaticSurrender: true, redRiverIsAi: false));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        Simulation simulation = Registry().Run(id).Simulation;
        Unit own = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.DeltaCompany);
        Unit other = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.RedRiverCompany);

        await Registry().ShutdownMyUnitAsync(id, delta.Actor, own.Id);
        Func<Task> foreign = () => Registry().ShutdownMyUnitAsync(id, delta.Actor, other.Id);

        simulation.Abatements.IsShutDown(own, 1).Should().BeTrue();
        await foreign.Should().ThrowAsync<InvalidOperationException>();
        simulation.Abatements.IsShutDown(other, 1).Should().BeFalse();

        PlayerView view = (await Session(delta.AccountId).ForPlayerAsync(id))!;
        view.Units.Single().ShutDownThisYear.Should().BeTrue();
    }

    [Fact]
    public async Task A_player_cancels_their_own_pending_bid_while_its_auction_is_open()
    {
        // The auction page lists one row per pending bid with a cancel control; this is the path
        // behind it, through the same owner check as every other player action.
        Guid id = Registry().Start(Build(automaticSurrender: true, redRiverIsAi: false));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        Simulation simulation = Registry().Run(id).Simulation;
        Unit own = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.DeltaCompany);
        decimal floor = simulation.Rules.AuctionFloorPrice;

        await Registry().BidAtAuctionAsync(id, delta.Actor, own.Id, 1, floor + 5m, 20_000m);
        int bidId = Registry().Run(id).Auctions.ForSection(1, 1).Bids.Should().ContainSingle().Subject.Id;

        await Registry().CancelBidAsync(id, delta.Actor, bidId);

        Registry().Run(id).Auctions.ForSection(1, 1).Bids.Should().BeEmpty();
        PlayerView view = (await Session(delta.AccountId).ForPlayerAsync(id))!;
        view.CurrentAuction!.MyBids.Should().BeEmpty("the screen lists the bids still resting, and none are");
    }

    [Fact]
    public async Task The_otc_picker_leaves_ai_units_out()
    {
        Guid id = Registry().Start(Build(automaticSurrender: true, redRiverIsAi: true));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        PlayerView view = (await Session(delta.AccountId).ForPlayerAsync(id))!;

        view.Counterparties.Should().BeEmpty("a bot never answers an OTC offer");
    }

    [Fact]
    public async Task System_info_carries_the_optional_rules_a_scenario_sets()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["parameters"]!["freeAllocationShareByYear"] = new JsonArray(0.8m, 0.7m, 0.6m);
        scenario["parameters"]!["carbonPenaltyMultiplier"] = 2m;
        scenario["parameters"]!["marketOrderVariationLimit"] = 0.05m;
        scenario["parameters"]!["emissionVariationRange"] = 0.03m;
        Guid id = Registry().Start(ScenarioLoader.LoadJson(scenario.ToJsonString(), "player-optional-rules"));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        SystemInfoView system = (await Session(delta.AccountId).ForPlayerAsync(id))!.System;

        system.FreeAllocationShare.Should().Be(0.8m, "the share shown is this year's from the schedule");
        system.CarbonPenaltyMultiplier.Should().Be(2m);
        system.MarketOrderVariationLimit.Should().Be(0.05m);
        system.EmissionVariationRange.Should().Be(0.03m);
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();

    [Fact]
    public async Task A_player_moves_holdings_between_their_own_units_and_not_to_another_companys()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["companies"]!.AsArray()
            .Single(company => (string?)company!["name"] == TestRunFactory.DeltaCompany)!["units"]!.AsArray()
            .Add(JsonNode.Parse("""
                { "name": "Delta Unit 2", "baselineEmissions": 100000, "normalOperatingProfit": 4000000, "offsetSupplyShare": 0.05 }
                """));
        Guid id = Registry().Start(ScenarioLoader.LoadJson(scenario.ToJsonString(), "player-transfer"));
        SimulationClockService driver = _host.CreateDriver();
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await driver.StartAsync(id);

        Simulation simulation = Registry().Run(id).Simulation;
        Unit first = simulation.Units.Single(unit => unit.Name == "Delta Unit 1");
        Unit second = simulation.Units.Single(unit => unit.Name == "Delta Unit 2");
        Unit other = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.RedRiverCompany);
        decimal before = simulation.Allotments.Allotted(first, Product.Allowance(1));

        await Registry().TransferHoldingsAsync(id, delta.Actor, first.Id, second.Id, "Vintage 1", 1_000m);
        Func<Task> foreign = () => Registry().TransferHoldingsAsync(id, delta.Actor, first.Id, other.Id, "Vintage 1", 1_000m);

        await foreign.Should().ThrowAsync<UnauthorizedAccessException>();
        simulation.Allotments.Allotted(first, Product.Allowance(1)).Should().Be(before - 1_000m);

        PlayerView view = (await Session(delta.AccountId).ForPlayerAsync(id))!;

        view.UnitHoldings.Should().HaveCount(2, "the Company Management card lists each unit's own share");
        view.UnitHoldings.Single(unit => unit.UnitId == second.Id).Allowances.Should().BeGreaterThan(0m);
    }

    private PlayerSession Session(int accountId) => new(
        Registry(),
        _host.Server.Services.GetRequiredService<IServiceScopeFactory>(),
        new FixedAuthenticationStateProvider(accountId));

    private static Simulation Build(bool automaticSurrender, bool redRiverIsAi)
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["parameters"]!["automaticSurrender"] = automaticSurrender;

        if (redRiverIsAi)
        {
            scenario["companies"]!.AsArray()
                .Single(company => (string?)company!["name"] == TestRunFactory.RedRiverCompany)!["ownerKind"] = "ai";
        }

        return ScenarioLoader.LoadJson(scenario.ToJsonString(), "player-rule-verbs");
    }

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
