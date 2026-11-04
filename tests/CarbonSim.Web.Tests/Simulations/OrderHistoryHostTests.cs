using System.Globalization;
using System.Security.Claims;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Run;
using CarbonSim.Web.Player;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// The player's trade history through the real host: one row per order however it ended, and an OTC
/// offer counted as an order of its own, because that is the way a seller places one.
/// </summary>
public sealed class OrderHistoryHostTests : IClassFixture<SimulationTestHost>
{
    private readonly SimulationTestHost _host;

    public OrderHistoryHostTests(SimulationTestHost host) => _host = host;

    [Fact]
    public async Task Each_order_is_one_row_with_what_it_did_and_a_cancelled_order_stays()
    {
        (SimulationRegistry runs, Guid id, SignedIn delta, SignedIn redRiver) = await StartAsync();

        // A fill in two legs is still one order, and a withdrawn order is still in the history.
        await runs.PlaceOrderAsync(id, redRiver.Actor, 2, "Vintage 1", "Sell", "Limit", 40m, 101m);
        await runs.PlaceOrderAsync(id, redRiver.Actor, 2, "Vintage 1", "Sell", "Limit", 60m, 102m);
        await runs.PlaceOrderAsync(id, delta.Actor, 1, "Vintage 1", "Buy", "Limit", 150m, 103m, fillPolicy: "ImmediateOrCancel");
        OrderOutcome resting = await runs.PlaceOrderAsync(id, delta.Actor, 1, "Vintage 1", "Sell", "Limit", 500m, 110m);
        await runs.CancelOrderAsync(id, delta.Actor, 1, resting.OrderId);

        PlayerView? view = await Session(delta.AccountId).ForPlayerAsync(id);

        view!.MyOrders.Should().HaveCount(2);

        OrderHistoryView cancelled = view.MyOrders[0];
        cancelled.Status.Should().Be("Cancelled", "newest first");
        cancelled.Side.Should().Be("Sell");
        cancelled.Filled.Should().Be(0m);
        cancelled.Cost.Should().Be(0m);
        cancelled.Counterparty.Should().BeEmpty();

        OrderHistoryView bought = view.MyOrders[1];
        bought.Year.Should().Be(1);
        bought.Product.Should().Be(ProductView.Allowance(1));
        bought.Kind.Should().Be("Limit");
        bought.Side.Should().Be("Buy");
        bought.FillPolicy.Should().Be("ImmediateOrCancel");
        bought.Price.Should().Be(103m);
        bought.TargetVolume.Should().Be(150m);
        bought.Filled.Should().Be(100m);
        bought.Cost.Should().Be((40m * 101m) + (60m * 102m));
        bought.Status.Should().Be("Cancelled", "what could not cross at once was cancelled");
        bought.Counterparty.Should().Be(TestRunFactory.RedRiverCompany);
    }

    [Fact]
    public async Task An_otc_offer_is_a_row_for_the_seller_whatever_its_answer_and_for_the_buyer_once_accepted()
    {
        (SimulationRegistry runs, Guid id, SignedIn delta, SignedIn redRiver) = await StartAsync();
        PlayerSession seller = Session(delta.AccountId);
        PlayerSession buyer = Session(redRiver.AccountId);

        long declined = await runs.SendOtcOfferAsync(id, delta.Actor, 1, 2, "Vintage 1", 111m, 10m);
        await runs.AnswerOtcOfferAsync(id, redRiver.Actor, 2, declined, false);
        long accepted = await runs.SendOtcOfferAsync(id, delta.Actor, 1, 2, "Vintage 1", 113m, 100m);

        (await buyer.ForPlayerAsync(id))!.MyOrders.Should().BeEmpty("an unanswered offer is the buyer's to decide, and declined is no deal of theirs");

        await runs.AnswerOtcOfferAsync(id, redRiver.Actor, 2, accepted, true);

        PlayerView sellerView = (await seller.ForPlayerAsync(id))!;
        sellerView.MyOrders.Select(row => (row.Kind, row.Side, row.Status, row.Filled, row.Cost)).Should().Equal(
            ("Otc", "Sell", "Accepted", 100m, 11_300m),
            ("Otc", "Sell", "Rejected", 0m, 0m));
        sellerView.MyOrders[0].Counterparty.Should().Be(TestRunFactory.RedRiverCompany);

        OrderHistoryView bought = (await buyer.ForPlayerAsync(id))!.MyOrders.Should().ContainSingle().Subject;
        bought.Side.Should().Be("Buy");
        bought.Filled.Should().Be(100m);
        bought.Counterparty.Should().Be(TestRunFactory.DeltaCompany);
    }

    private async Task<(SimulationRegistry Runs, Guid Id, SignedIn Delta, SignedIn RedRiver)> StartAsync()
    {
        Simulation simulation = TestRunFactory.Build();
        SimulationRegistry runs = _host.Server.Services.GetRequiredService<SimulationRegistry>();
        Guid id = runs.Start(simulation);
        SignedIn delta = await _host.SignInAsync(TestRunFactory.DeltaCompany);
        SignedIn redRiver = await _host.SignInAsync(TestRunFactory.RedRiverCompany);
        await _host.CreateDriver().StartAsync(id);
        simulation.Ledger.Grant(simulation.FindUnit(1).Company, Product.Allowance(1), 1_000m);
        simulation.Ledger.Grant(simulation.FindUnit(2).Company, Product.Allowance(1), 1_000m);

        return (runs, id, delta, redRiver);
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
