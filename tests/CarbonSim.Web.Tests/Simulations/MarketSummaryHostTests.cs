using System.Globalization;
using System.Security.Claims;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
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
