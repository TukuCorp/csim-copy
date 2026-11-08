using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Simulations;
using FluentAssertions;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests.Simulations;

/// <summary>
/// An OTC offer is private to the seller and the unit it is addressed to: the hub tells each company
/// about the copies it is a party to and nobody else, price and state included.
/// </summary>
public sealed class OtcBroadcastPrivacyTests : IClassFixture<SimulationTestHost>, IAsyncLifetime
{
    private readonly SimulationTestHost _host;
    private readonly Dictionary<string, ConcurrentQueue<HubEvent>> _heard = [];
    private readonly List<HubConnection> _connections = [];
    private readonly Dictionary<string, SignedIn> _players = [];
    private Simulation _simulation = null!;
    private Guid _simulationId;

    public OtcBroadcastPrivacyTests(SimulationTestHost host)
    {
        _host = host;
    }

    public async Task InitializeAsync()
    {
        JsonNode scenario = JsonNode.Parse(TestRunFactory.ScenarioJson)!;
        JsonArray companies = scenario["companies"]!.AsArray();
        JsonNode mekong = companies[1]!.DeepClone();
        mekong["name"] = TestRunFactory.MekongCompany;
        mekong["units"]![0]!["name"] = "Mekong Unit 1";
        companies.Add(mekong);
        _simulation = ScenarioLoader.LoadJson(scenario.ToJsonString(), "otc-privacy");
        _simulationId = Registry().Start(_simulation);
        await _host.CreateDriver().StartAsync(_simulationId);

        foreach (string company in new[] { TestRunFactory.DeltaCompany, TestRunFactory.RedRiverCompany, TestRunFactory.MekongCompany })
        {
            SignedIn player = await _host.SignInAsync(company);
            ConcurrentQueue<HubEvent> heard = new();
            HubConnection connection = _host.CreateHubBuilder(player.Cookie).Build();
            connection.On<long, string, string, string, decimal, decimal>(
                "OtcOfferReceived",
                (id, seller, buyer, product, price, volume) => heard.Enqueue(new HubEvent("OtcOfferReceived", [id, seller, buyer, product, price, volume])));
            connection.On<long, string>(
                "OtcOfferResolved",
                (id, state) => heard.Enqueue(new HubEvent("OtcOfferResolved", [id, state])));
            connection.On<string, string, int>(
                "MessageReceived",
                (from, text, year) => heard.Enqueue(new HubEvent("MessageReceived", [from, text, year])));
            await connection.StartAsync();
            await connection.InvokeAsync("JoinSimulation", _simulationId);
            _connections.Add(connection);
            _heard[company] = heard;
            _players[company] = player;
        }
    }

    public async Task DisposeAsync()
    {
        foreach (HubConnection connection in _connections)
        {
            await connection.DisposeAsync();
        }
    }

    [Fact]
    public async Task An_offer_reaches_only_the_seller_and_the_unit_it_is_addressed_to()
    {
        Unit seller = Unit("Delta Unit 1");
        _simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);

        long offer = await Registry().SendOtcOfferAsync(
            _simulationId, _players[TestRunFactory.DeltaCompany].Actor, seller.Id, Unit("Red River Unit 1").Id, "Vintage 1", 110m, 100m);
        await Registry().AnswerOtcOfferAsync(
            _simulationId, _players[TestRunFactory.RedRiverCompany].Actor, Unit("Red River Unit 1").Id, offer, accept: false);
        await SettleAsync();

        Ids(TestRunFactory.DeltaCompany, "OtcOfferReceived").Should().Equal(offer);
        Ids(TestRunFactory.RedRiverCompany, "OtcOfferReceived").Should().Equal(offer);
        Ids(TestRunFactory.DeltaCompany, "OtcOfferResolved").Should().Equal(offer);
        Ids(TestRunFactory.RedRiverCompany, "OtcOfferResolved").Should().Equal(offer);
        _heard[TestRunFactory.MekongCompany].Where(@event => @event.Method.StartsWith("OtcOffer", StringComparison.Ordinal))
            .Should().BeEmpty("Mekong is not a party to the offer, so it hears neither the offer nor its price nor how it ended");
    }

    [Fact]
    public async Task Each_partner_hears_only_its_own_copy_and_only_the_one_who_missed_it_hears_it_missed()
    {
        Unit seller = Unit("Delta Unit 1");
        Unit redRiver = Unit("Red River Unit 1");
        _simulation.Ledger.Grant(seller.Company, Product.Allowance(1), 1_000m);

        long first = await Registry().SendOtcOfferAsync(
            _simulationId, _players[TestRunFactory.DeltaCompany].Actor, seller.Id,
            [redRiver.Id, Unit("Mekong Unit 1").Id], "Vintage 1", 110m, 100m);
        OtcMarket otc = Registry().Run(_simulationId).MarketsOf(seller.Company).Otc;
        long group = otc.Offers.Single(offer => offer.Id == first).GroupId;
        long[] copies = [.. otc.Offers.Where(offer => offer.GroupId == group).Select(offer => offer.Id)];

        await Registry().AnswerOtcOfferAsync(
            _simulationId, _players[TestRunFactory.RedRiverCompany].Actor, redRiver.Id, copies[0], accept: true);
        await SettleAsync();

        copies.Should().HaveCount(2, "one send to two partners makes one copy each");
        Ids(TestRunFactory.DeltaCompany, "OtcOfferReceived").Should().Equal(copies[0], copies[1]);
        Ids(TestRunFactory.RedRiverCompany, "OtcOfferReceived").Should().Equal(copies[0]);
        Ids(TestRunFactory.MekongCompany, "OtcOfferReceived").Should().Equal(copies[1]);
        Resolutions(TestRunFactory.RedRiverCompany).Should().Equal((copies[0], "Accepted"));
        Resolutions(TestRunFactory.MekongCompany).Should().Equal((copies[1], "Missed"));
        Resolutions(TestRunFactory.DeltaCompany).Should().BeEquivalentTo([(copies[0], "Accepted"), (copies[1], "Missed")]);
    }

    private Unit Unit(string name) => _simulation.Units.Single(unit => unit.Name == name);

    private long[] Ids(string company, string method) =>
        [.. _heard[company].Where(@event => @event.Method == method).Select(@event => (long)@event.Args[0]!)];

    private (long, string)[] Resolutions(string company) =>
        [.. _heard[company].Where(@event => @event.Method == "OtcOfferResolved").Select(@event => ((long)@event.Args[0]!, (string)@event.Args[1]!))];

    /// <summary>
    /// A room message goes to every watcher after the offer's messages, and each connection hears the
    /// hub in the order it spoke, so once all three have it nothing about the offer is still on its way.
    /// </summary>
    private async Task SettleAsync()
    {
        await Registry().PostMessageAsync(_simulationId, _players[TestRunFactory.DeltaCompany].Actor, "marker");

        for (int attempt = 0; attempt < 50 && !_heard.Values.All(heard => heard.Any(@event => @event.Method == "MessageReceived")); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
        }

        _heard.Values.Should().OnlyContain(heard => heard.Any(@event => @event.Method == "MessageReceived"), "every watcher hears the room");
    }

    private SimulationRegistry Registry() => _host.Server.Services.GetRequiredService<SimulationRegistry>();
}
