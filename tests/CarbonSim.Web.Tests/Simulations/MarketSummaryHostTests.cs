using System.Globalization;
using System.Security.Claims;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>The exchange strip's per-product auction and OTC figures, read through the real host.</summary>
public sealed class MarketSummaryHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public MarketSummaryHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task Each_product_carries_its_own_auction_prices_and_otc_best_bid()
    {
        Simulation simulation = TestRunFactory.Build();
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        await _host.CreateDriver().StartAsync(id);
        simulation.Ledger.Grant(simulation.FindUnit(1).Company, Product.Allowance(1), 1_000m);

        Auction auction = runs.Run(id).Auctions.ForSection(1, 1);
        auction.PlaceBid(simulation.FindUnit(1), 1, 140m, 1_000_000m);
        decimal cleared = auction.Clear().Single(result => result.Vintage == 1).ClearingPrice!.Value;

        await runs.SendOtcOfferAsync(id, delta.Actor, 1, 2, "Vintage 1", 111m, 10m);
        await runs.SendOtcOfferAsync(id, delta.Actor, 1, 2, "Vintage 1", 113m, 10m);

        PlayerView? view = await Session(delta.AccountId).ForPlayerAsync(id);
        ProductBookView vintage1 = view!.Books.Single(book => book.Product.Key == "Vintage 1");
        ProductBookView offset = view.Books.Single(book => book.Product.IsOffset);

        vintage1.OtcBestBid.Should().Be(113m);
        vintage1.AuctionPrices.Should().Be(new AuctionPriceSummaryView(cleared, cleared, cleared, cleared));
        offset.OtcBestBid.Should().BeNull();
        offset.AuctionPrices.Should().BeNull("offsets are not auctioned");
    }

    /// <summary>
    /// An OTC offer is addressed to one buyer, so only the two parties see it. The strip's top open
    /// offer reads the offers the player can see, and a company outside an offer learns nothing of it.
    /// </summary>
    [Fact]
    public async Task The_otc_top_open_offer_counts_only_offers_the_player_is_a_party_to()
    {
        Simulation simulation = ScenarioLoader.LoadJson(
            TestRunFactory.ScenarioJson
                .Replace("\"name\": \"Hub test run\"", "\"name\": \"Hub three-company run\"", StringComparison.Ordinal)
                .Replace(
                    "\"companies\": [",
                    $$"""
                    "companies": [
                        {
                          "name": "{{TestRunFactory.MekongCompany}}",
                          "sector": "Power",
                          "ownerKind": "human",
                          "capital": 1000000000,
                          "overdraftLimit": 0,
                          "units": [
                            { "name": "Mekong Unit 1", "baselineEmissions": 100000, "normalOperatingProfit": 4000000 }
                          ]
                        },
                    """,
                    StringComparison.Ordinal),
            "hub-three-company");
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        Unit deltaUnit = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.DeltaCompany);
        Unit redRiverUnit = simulation.Units.Single(unit => unit.Company.Name == TestRunFactory.RedRiverCompany);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        SignedIn mekong = await _host.SignInAsync(TestRunFactory.MekongCompany);
        await _host.CreateDriver().StartAsync(id);
        simulation.Ledger.Grant(deltaUnit.Company, Product.Allowance(1), 1_000m);

        await runs.SendOtcOfferAsync(id, delta.Actor, deltaUnit.Id, redRiverUnit.Id, "Vintage 1", 125m, 10m);

        static decimal? TopOpenOffer(PlayerView? view) =>
            view!.Books.Single(book => book.Product.Key == "Vintage 1").OtcBestBid;

        TopOpenOffer(await Session(delta.AccountId).ForPlayerAsync(id)).Should().Be(125m, "the seller made the offer");
        TopOpenOffer(await Session(redRiver.AccountId).ForPlayerAsync(id)).Should().Be(125m, "the offer is addressed to the buyer");
        TopOpenOffer(await Session(mekong.AccountId).ForPlayerAsync(id)).Should().BeNull("another company's private offer must not leak");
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
