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

/// <summary>
/// The Trade Activity figures are read off the run: the orders a book has taken, the volume of every
/// trade in it (more than the ten the screen lists), and when in the year each trade went off.
/// </summary>
public sealed class TradeActivityHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public TradeActivityHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task A_book_counts_its_orders_and_adds_up_every_trade()
    {
        Simulation simulation = TestRunFactory.Build();
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        simulation.Ledger.Grant(simulation.FindUnit(1).Company, Product.Allowance(1), 1_000m);
        PlayerSession session = Session(delta.AccountId);
        _host.FakeTime.Advance(TimeSpan.FromMinutes(1));

        // Eleven trades of 10 t: one more than the screen lists.
        for (int trade = 0; trade < 11; trade++)
        {
            await runs.PlaceOrderAsync(id, delta.Actor, 1, "Vintage 1", "Sell", "Limit", 10m, 110m);
            await runs.PlaceOrderAsync(id, redRiver.Actor, 2, "Vintage 1", "Buy", "Limit", 10m, 110m);
        }

        // One more order that rests on the book without trading.
        await runs.PlaceOrderAsync(id, redRiver.Actor, 2, "Vintage 1", "Buy", "Limit", 10m, 105m);

        ProductBookView book = (await session.ForPlayerAsync(id))!.Books.Single(candidate => candidate.Product.Key == "Vintage 1");

        book.RecentTrades.Should().HaveCount(10);
        book.TotalVolume.Should().Be(110m, "every trade counts, not only the ten listed");
        book.OrdersAccepted.Should().Be(23, "22 orders traded and one is resting");
        book.RecentTrades[0].AtYearOffset.Should().Be(TimeSpan.FromMinutes(1), "the trades went off a minute into the year");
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
