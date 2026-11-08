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
/// A company never reads "taken by another buyer" for an offer it took itself: a missed copy
/// whose offer group was accepted by one of the company's own units stays out of its missed
/// list, while a partner whose copy nobody took still sees it missed.
/// </summary>
public sealed class MissedOfferHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public MissedOfferHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task One_offer_to_two_units_of_one_company_is_taken_once_and_that_company_never_reads_it_missed()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["companies"]![1]!["units"]!.AsArray().Add(JsonNode.Parse("""{ "name": "Red River Unit 2", "baselineEmissions": 100000, "normalOperatingProfit": 4000000 }"""));
        Simulation simulation = ScenarioLoader.LoadJson(scenario.ToJsonString(), "otc-missed-own");
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        Unit seller = simulation.Units.Single(unit => unit.Name == "Delta Unit 1");
        Unit first = simulation.Units.Single(unit => unit.Name == "Red River Unit 1");
        Unit second = simulation.Units.Single(unit => unit.Name == "Red River Unit 2");
        simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);
        decimal before = simulation.Ledger.Available(seller.Company, Product.Allowance(1));

        long group = await runs.SendOtcOfferAsync(id, delta.Actor, seller.Id, [first.Id, second.Id], "Vintage 1", 110m, 100m);
        long firstOffer = runs.Run(id).Otc.Offers.Single(offer => offer.GroupId == group && offer.Buyer.Id == first.Id).Id;
        await runs.AnswerOtcOfferAsync(id, redRiver.Actor, first.Id, firstOffer, accept: true);

        PlayerView takerView = (await Session(redRiver.AccountId).ForPlayerAsync(id))!;

        takerView.MissedOffers.Should().BeEmpty("Red River took the offer, so it did not miss it");
        simulation.Ledger.Available(seller.Company, Product.Allowance(1)).Should().Be(before - 100m, "the 100 t were sold once");
    }

    [Fact]
    public async Task Only_a_partner_that_did_not_take_the_offer_sees_it_missed()
    {
        // Delta Unit 1 offers to Red River Unit 1 and to Delta Unit 2; Red River takes its
        // copy, so only Delta still reads a missed copy (for its second unit).
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        scenario["companies"]![0]!["units"]!.AsArray().Add(JsonNode.Parse("""{ "name": "Delta Unit 2", "baselineEmissions": 100000, "normalOperatingProfit": 4000000 }"""));
        Simulation simulation = ScenarioLoader.LoadJson(scenario.ToJsonString(), "otc-missed-other");
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        Unit seller = simulation.Units.Single(unit => unit.Name == "Delta Unit 1");
        Unit taker = simulation.Units.Single(unit => unit.Name == "Red River Unit 1");
        Unit other = simulation.Units.Single(unit => unit.Name == "Delta Unit 2");
        simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);

        long group = await runs.SendOtcOfferAsync(id, delta.Actor, seller.Id, [taker.Id, other.Id], "Vintage 1", 110m, 100m);
        long takenOffer = runs.Run(id).Otc.Offers.Single(offer => offer.GroupId == group && offer.Buyer.Id == taker.Id).Id;
        await runs.AnswerOtcOfferAsync(id, redRiver.Actor, taker.Id, takenOffer, accept: true);

        PlayerView takerView = (await Session(redRiver.AccountId).ForPlayerAsync(id))!;
        PlayerView sellerView = (await Session(delta.AccountId).ForPlayerAsync(id))!;

        takerView.MissedOffers.Should().BeEmpty("Red River took the offer, so it did not miss it");
        sellerView.MissedOffers.Should().ContainSingle("only the partner that did not take the offer sees it missed").Which.State.Should().Be("Missed");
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
