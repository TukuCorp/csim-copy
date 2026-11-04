using System.Security.Claims;
using System.Text.Json.Nodes;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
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

    [Fact]
    public async Task An_order_without_partial_fills_rests_until_one_counterparty_can_fill_it_whole()
    {
        Simulation simulation = TestRunFactory.Build();
        Guid id = Registry().Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        simulation.Ledger.Grant(simulation.FindUnit(1).Company, Product.Allowance(1), 1_000m);

        await Registry().PlaceOrderAsync(id, delta.Actor, 1, "Vintage 1", "Sell", "Limit", 40m, 105m);
        OrderOutcome waiting = await Registry().PlaceOrderAsync(id, redRiver.Actor, 2, "Vintage 1", "Buy", "Limit", 100m, 110m, fillPolicy: "AllOrNone");

        waiting.Filled.Should().Be(0m);
        waiting.Resting.Should().Be(100m, "40 t cannot fill it whole, so it waits on the book");

        await Registry().PlaceOrderAsync(id, delta.Actor, 1, "Vintage 1", "Sell", "Limit", 100m, 105m);

        simulation.Journal.Trades.Where(trade => trade.Channel == TradeChannel.Exchange)
            .Should().ContainSingle().Which.Volume.Should().Be(100m);
    }

    [Fact]
    public async Task One_offer_to_two_units_of_one_company_is_taken_once_and_that_company_never_reads_it_missed()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        JsonArray redRiverUnits = scenario["companies"]![1]!["units"]!.AsArray();
        redRiverUnits.Add(JsonNode.Parse("""{ "name": "Red River Unit 2", "baselineEmissions": 100000, "normalOperatingProfit": 4000000 }"""));
        Simulation simulation = ScenarioLoader.LoadJson(scenario.ToJsonString(), "otc-several");
        Guid id = Registry().Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        Unit seller = simulation.Units.Single(unit => unit.Name == "Delta Unit 1");
        Unit first = simulation.Units.Single(unit => unit.Name == "Red River Unit 1");
        Unit second = simulation.Units.Single(unit => unit.Name == "Red River Unit 2");
        simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);
        decimal before = simulation.Ledger.Available(seller.Company, Product.Allowance(1));

        IReadOnlyList<long> offers = await Registry().SendOtcOfferAsync(id, delta.Actor, seller.Id, [first.Id, second.Id], "Vintage 1", 110m, 100m);
        await Registry().AnswerOtcOfferAsync(id, redRiver.Actor, second.Id, offers[1], accept: true);

        PlayerView buyerView = (await Session(redRiver.AccountId).ForPlayerAsync(id))!;
        PlayerView sellerView = (await Session(delta.AccountId).ForPlayerAsync(id))!;

        buyerView.OffersToAnswer.Should().BeEmpty("the copy to the first unit can no longer be taken");
        buyerView.OffersReceived.Should().NotContain(offer => offer.State == "Missed", "Red River took the offer, so it did not miss it");
        buyerView.OffersReceived.Should().Contain(offer => offer.Id == offers[1] && offer.State == "Accepted");
        sellerView.MyOffers.Select(offer => (offer.Id, offer.State)).Should().Contain([(offers[0], "Missed"), (offers[1], "Accepted")]);
        simulation.Ledger.Available(seller.Company, Product.Allowance(1)).Should().Be(before - 100m, "the 100 t were sold once");
    }

    [Fact]
    public async Task Only_a_partner_that_did_not_get_the_offer_sees_it_missed()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        JsonArray companies = scenario["companies"]!.AsArray();
        JsonNode mekong = companies[1]!.DeepClone();
        mekong["name"] = TestRunFactory.MekongCompany;
        mekong["units"]![0]!["name"] = "Mekong Unit 1";
        companies.Add(mekong);
        Simulation simulation = ScenarioLoader.LoadJson(scenario.ToJsonString(), "otc-missed");
        Guid id = Registry().Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        SignedIn mekongPlayer = await _host.SignInAsync(TestRunFactory.MekongCompany);
        await _host.CreateDriver().StartAsync(id);
        Unit seller = simulation.Units.Single(unit => unit.Name == "Delta Unit 1");
        Unit taker = simulation.Units.Single(unit => unit.Name == "Red River Unit 1");
        Unit other = simulation.Units.Single(unit => unit.Name == "Mekong Unit 1");
        simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);

        IReadOnlyList<long> offers = await Registry().SendOtcOfferAsync(id, delta.Actor, seller.Id, [taker.Id, other.Id], "Vintage 1", 110m, 100m);
        await Registry().AnswerOtcOfferAsync(id, redRiver.Actor, taker.Id, offers[0], accept: true);

        PlayerView takerView = (await Session(redRiver.AccountId).ForPlayerAsync(id))!;
        PlayerView otherView = (await Session(mekongPlayer.AccountId).ForPlayerAsync(id))!;

        otherView.OffersReceived.Select(offer => (offer.Id, offer.State)).Should().Equal((offers[1], "Missed"));
        takerView.OffersReceived.Select(offer => (offer.Id, offer.State)).Should().Equal((offers[0], "Accepted"));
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
