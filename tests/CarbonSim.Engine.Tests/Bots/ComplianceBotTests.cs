using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Bots;

public sealed class ComplianceBotTests
{
    /// <summary>
    /// One run of the little test scenario, played through the run module. This suite plays time
    /// rather than the year's economy - it grants no free allocation and reconciles nothing - so its
    /// year boundaries stay clock calls; everything that trades goes through the module.
    /// </summary>
    private sealed record Run(SimulationRun Module, TestTimeProvider Time, BotMarkets Markets)
    {
        public Simulation Simulation => Module.Simulation;

        public SimulationClock Clock => Module.Clock;

        public SimulationBots Bots => Module.Bots ?? throw new InvalidOperationException("This run always has bots.");
    }

    private static Run Build(
        BotDifficulty difficulty = BotDifficulty.Normal,
        ulong seed = 1,
        bool automateHumans = false,
        decimal forwardVintageShare = 0m)
    {
        Simulation simulation = TestSimulation.Build(seed: seed, forwardVintageShare: forwardVintageShare);
        SimulationBots bots = SimulationBots.Create(simulation, BotSettings.For(difficulty));

        if (automateHumans)
        {
            foreach (Unit unit in simulation.Units.Where(unit => unit.Company.Owner.Kind == PlayerKind.Human))
            {
                unit.AutoTrade = true;
            }

            // The fleet is built again after the switches, as it always was: the first draw is spent,
            // and these tests' seeded expectations were written against the second.
            bots = SimulationBots.Create(simulation, BotSettings.For(difficulty));
        }

        TestTimeProvider time = new();
        SimulationRun module = SimulationRun.Create(simulation, time, bots);

        module.Clock.Start();

        return new Run(module, time, new BotMarkets(module.Exchange, module.Otc, module.Auctions));
    }

    private static IReadOnlyList<BotAction> Advance(Run run, TimeSpan amount)
    {
        run.Time.Advance(amount);

        return run.Module.Advance().BotActions;
    }

    [Fact]
    public void A_company_already_covered_abates_only_where_the_project_pays_for_itself()
    {
        // A covered company has no tonne for a costly project to replace, and building one would only
        // leave it with an allowance to sell by the year end. A project that earns more than it costs
        // is worth building either way (FAQ #8: the AI acts rationally).
        Run run = Build(automateHumans: true);
        Simulation simulation = run.Simulation;
        Company company = simulation.FindCompany(3);
        simulation.Ledger.Grant(company, Product.Allowance(1), new Standing(simulation).Emissions(company, 1));

        Advance(run, TimeSpan.FromMinutes(1));

        var projects = simulation.Abatements.For(simulation.FindUnit(3));

        projects.Select(project => project.Option.Code).Should().Contain("P3", "the project pays for itself");
        projects.Select(project => project.Option.Code).Should().NotContain("P1", "a costly project has no tonne to replace");
    }

    /// <summary>
    /// The regulator's change of the rules must reach the market inside one virtual month: the
    /// envelope is a month of a twenty-minute year, which is 1:40, and the bots re-open their
    /// passes on the spot when the run's revision moves.
    /// </summary>
    [Fact]
    public void A_change_of_the_rules_moves_the_books_quotes_within_a_month()
    {
        Run run = Build(automateHumans: true);
        Product vintage1 = Product.Allowance(1);

        // Four minutes in (a fifth of the year, the end of the 12-20% quoting window, so every bot has
        // quoted whatever its draw): the fleet's quotes are on the book, either side of the hundred floor.
        Advance(run, TimeSpan.FromMinutes(4));

        OrderBook book = run.Markets.Exchange.Book(vintage1);
        decimal bidBefore = book.BestBid ?? 0m;
        decimal offerBefore = book.BestOffer ?? 0m;

        bidBefore.Should().BePositive("the fleet has quoted by now");

        // The regulator raises the floor through the run module, which is the only thing that moves a
        // collar: it tells the bots the ground has moved, and they re-quote within the exchange's band.
        run.Module.ChangeCollar(140m, null);

        // One virtual month later - 2 of the year's 20 minutes - the book has moved with it.
        Advance(run, TimeSpan.FromMinutes(2));

        decimal bidAfter = book.BestBid ?? 0m;
        decimal offerAfter = book.BestOffer ?? 0m;

        bidAfter.Should().BeGreaterThan(bidBefore, "the fleet values a tonne at the new floor and bids it up");
    }

    /// <summary>
    /// A book left crossed by a rule change is a market that cannot trade. The collar does not move
    /// the exchange's band, and the fleet re-quotes inside it, so every new bid meets the offers
    /// already resting rather than standing above them.
    /// </summary>
    [Fact]
    public void Raising_the_floor_leaves_no_crossed_book()
    {
        Run run = Build(automateHumans: true);
        Product vintage1 = Product.Allowance(1);

        // One company far longer than it can bank, so the book has both sides by minute four, the end
        // of the 12-20% quoting window.
        run.Simulation.Ledger.Grant(run.Simulation.FindCompany(1), vintage1, 50_000_000m);

        Advance(run, TimeSpan.FromMinutes(4));

        OrderBook book = run.Markets.Exchange.Book(vintage1);

        (book.BestOffer ?? 0m).Should().BePositive("the fleet has offered by now");

        run.Module.ChangeCollar(140m, null);

        if (book.BestBid is { } bid && book.BestOffer is { } offer)
        {
            bid.Should().BeLessThan(offer, "the book is not crossed");
        }

        Advance(run, TimeSpan.FromMinutes(2));

        book.BestOffer.Should().NotBeNull("the fleet has re-quoted by now");
        (book.BestBid ?? 0m).Should().BeLessThan(book.BestOffer!.Value, "nor after the market re-quotes");
    }

    /// <summary>
    /// A book of two prices is not a book: the fleet quotes its own rung of the ladder so the top
    /// levels differ and a reader can see depth rather than a wall at one number.
    /// </summary>
    [Fact]
    public void The_fleet_quotes_a_ladder_rather_than_one_price()
    {
        Run run = Build(automateHumans: true);

        run.Simulation.Ledger.Grant(run.Simulation.FindCompany(1), Product.Allowance(1), 50_000_000m);

        // A quarter of the way in: every bot has had its quoting pass (12-20% of the year).
        Advance(run, TimeSpan.FromMinutes(5));

        OrderBook book = run.Markets.Exchange.Book(Product.Allowance(1));

        book.OpenOrders.Select(order => order.Price).Distinct().Should().HaveCountGreaterThan(
            1, "each bot quotes its own rung, so the ladder has more than one level");
    }

    [Fact]
    public void The_difficulties_differ_in_margin_noise_and_appetite()
    {
        BotSettings easy = BotSettings.For(BotDifficulty.Easy);
        BotSettings normal = BotSettings.For(BotDifficulty.Normal);
        BotSettings hard = BotSettings.For(BotDifficulty.Hard);

        easy.AbatementMargin.Should().BeLessThan(normal.AbatementMargin).And.BeLessThan(hard.AbatementMargin);
        hard.BidPriceNoise.Should().BeLessThan(normal.BidPriceNoise).And.BeLessThan(easy.BidPriceNoise);
        hard.BidVolumeFraction.Should().BeGreaterThan(easy.BidVolumeFraction);
        hard.OffsetDiscount.Should().BeLessThan(easy.OffsetDiscount, "a sharper bot knows offsets are worth more");
    }

    [Fact]
    public void Only_ai_companies_and_autotrade_units_have_a_bot()
    {
        Run withoutAssistance = Build();
        Run withAssistance = Build(automateHumans: true);

        withoutAssistance.Bots.Bots.Should().ContainSingle()
            .Which.Company.Name.Should().Be("AI Power 1");
        withAssistance.Bots.Bots.Should().HaveCount(3);
        withAssistance.Bots.Bots.Single(bot => bot.Company.Name == "AI Power 1").Units.Should().ContainSingle();
    }

    [Fact]
    public void A_bot_implements_abatement_it_can_afford_while_it_beats_the_allowance_price()
    {
        Run run = Build();
        Unit unit = run.Simulation.FindUnit(3);

        Advance(run, TimeSpan.FromSeconds(30));

        // Cheapest net cost per tonne first, and only what beats the expected allowance price.
        run.Simulation.Abatements.For(unit).Select(project => project.Option.Code).Should().Equal("P3", "P1");
        run.Simulation.Abatements.For(unit).Select(project => project.Option.Code)
            .Should().NotContain("P2", "the retrofit costs 290 a tonne, far above the expected allowance price");
        unit.Company.Capital.Should().BeLessThan(TestSimulation.CompanyCapital);
    }

    [Fact]
    public void A_bot_leaves_the_projects_it_cannot_finish_in_time()
    {
        Run run = Build();
        Unit unit = run.Simulation.FindUnit(3);

        // Two years in, the two-year retrofit still fits; by year 3 it does not.
        Advance(run, TimeSpan.FromMinutes(20));
        run.Clock.EndYear();
        run.Clock.BeginNextYear();
        Advance(run, TimeSpan.FromMinutes(20));
        run.Clock.EndYear();
        run.Clock.BeginNextYear();
        Advance(run, TimeSpan.FromSeconds(30));

        run.Simulation.Abatements.For(unit).Select(project => project.Option.Code)
            .Should().NotContain("P2", "a two year build started in the last year would never run");
    }

    [Fact]
    public void A_bot_builds_nothing_that_would_start_operating_after_the_run_ends()
    {
        // FAQ #4: do not implement an abatement that will produce no reductions before the end.
        // In a one-year run every project on the menu takes at least a year to build.
        Simulation simulation = TestSimulation.Build(years: 1);
        TestTimeProvider time = new();
        SimulationRun module = SimulationRun.Create(simulation, time, SimulationBots.Create(simulation, BotSettings.For(BotDifficulty.Normal)));
        module.Clock.Start();

        time.Advance(TimeSpan.FromMinutes(10));
        IReadOnlyList<BotAction> actions = module.Advance().BotActions;

        actions.Should().Contain(action => action.Trigger == BotTrigger.Abatement || action.Trigger == BotTrigger.Trade, "the bot has had its turn");
        simulation.Abatements.For(simulation.FindUnit(3)).Should().BeEmpty("nothing built in the only year would ever run");
    }

    [Fact]
    public void In_the_last_year_a_long_bot_offers_everything_beyond_what_it_must_surrender()
    {
        // A tonne banked out of the run's last year is never used (FAQ #14), so a long bot keeps only
        // what its obligation needs, offsets counted, and offers the rest.
        Run run = Build();
        Company bot = run.Simulation.FindCompany(3);
        Advance(run, TimeSpan.FromMinutes(20));
        run.Clock.EndYear();
        run.Clock.BeginNextYear();
        Advance(run, TimeSpan.FromMinutes(20));
        run.Clock.EndYear();
        run.Clock.BeginNextYear();

        Standing standing = new(run.Simulation);
        decimal emissions = standing.Emissions(bot, 3);
        run.Simulation.Ledger.Grant(bot, Product.Offset, Math.Round(emissions * 0.05m, 0, MidpointRounding.AwayFromZero));
        run.Simulation.Ledger.Grant(bot, Product.Allowance(3), emissions * 2m);
        decimal need = emissions - standing.OffsetsUsable(bot, 3);

        Advance(run, TimeSpan.FromMinutes(5));

        // Held counts what is set aside for the bot's own offers, so it is the same before and after.
        decimal offered = run.Markets.Exchange.Book(Product.Allowance(3)).OpenOrders
            .Where(order => ReferenceEquals(order.Company, bot) && order.Side == OrderSide.Sell)
            .Sum(order => order.Remaining);

        offered.Should().Be(standing.HeldAllowances(bot, 3) - need, "everything above the obligation, offsets counted");
    }

    [Fact]
    public void A_short_bot_late_in_the_year_keeps_one_offset_bid_rather_than_two()
    {
        Run run = Build();
        Company bot = run.Simulation.FindCompany(3);
        decimal usable = run.Simulation.Allocation.BausEmissionsFor(bot, 1) * run.Simulation.Rules.OffsetUsageLimit;

        // Nobody sells offsets, so the early bid rests; the late pass must replace it, not add to it.
        Advance(run, TimeSpan.FromMinutes(17));

        run.Markets.Exchange.Book(Product.Offset).OpenOrders
            .Where(order => ReferenceEquals(order.Company, bot) && order.Side == OrderSide.Buy)
            .Sum(order => order.Remaining)
            .Should().BeLessThanOrEqualTo(usable, "a bot bids for no more offsets than it can surrender");
    }

    [Fact]
    public void A_bot_bids_a_share_of_its_shortfall_at_auction_and_only_once_per_auction()
    {
        Run run = Build();
        Unit unit = run.Simulation.FindUnit(3);
        decimal shortfall = run.Bots.Bots.Single().Shortfall(run.Simulation, 1);

        Advance(run, TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        Auction auction = run.Markets.Schedule.ForSection(1, 1);
        int bidsAfterFirstTurn = auction.Bids.Count;

        Advance(run, TimeSpan.FromSeconds(10));

        bidsAfterFirstTurn.Should().Be(1, "a bot bids once per auction");
        auction.Bids.Should().HaveCount(1);
        auction.Bids[0].Unit.Should().BeSameAs(unit);
        // The year's need is spread over the auctions left in the year at the Normal appetite,
        // so the first of the four auctions takes a quarter of nine tenths of it.
        auction.Bids[0].Volume.Should().BeApproximately(shortfall * 0.9m / 4m, 1m);
        auction.Bids[0].Price.Should().BeInRange(100m, 300m);
    }

    /// <summary>
    /// E10 demand: the original's auctions sell current and future vintages and its bots buy both.
    /// The year's last auction is the last sure chance to cover this year, so a bot that still has
    /// money behind that bid also takes part of next year's expected shortfall forward (the E10
    /// sweep in swarm-e10.md).
    /// </summary>
    [Fact]
    public void A_bot_buys_part_of_next_year_s_shortfall_in_the_year_s_last_forward_lot()
    {
        Run run = Build(forwardVintageShare: 0.20m);
        Simulation simulation = run.Simulation;
        Unit unit = simulation.FindUnit(3);

        // The year runs twenty minutes in four sections: the last auction opens at fifteen.
        Advance(run, TimeSpan.FromSeconds(899));
        decimal expected = new Standing(simulation).Shortfall(simulation.FindCompany(3), 2);
        Advance(run, TimeSpan.FromMinutes(1));

        Auction last = run.Markets.Schedule.ForSection(1, 4);
        last.Lots.Should().Contain(lot => lot.Vintage == 2 && lot.IsForward);
        AuctionBid forward = last.Bids.Single(bid => bid.Vintage == 2);
        forward.Unit.Should().BeSameAs(unit);
        forward.Volume.Should().BeApproximately(expected * 0.30m, 1m);
        forward.Volume.Should().Be(decimal.Truncate(forward.Volume), "every bid is for whole tonnes");

        // A tonne a vintage ahead is worth less than one this year: ten per cent under the price
        // the bot bids for the current vintage in the same auction.
        AuctionBid current = last.Bids.Single(bid => bid.Vintage == 1 && ReferenceEquals(bid.Unit, unit));
        forward.Price.Should().BeApproximately(current.Price * 0.90m, 0.01m);
    }

    /// <summary>
    /// Cash spent on forward cover early in the year is cash the bot cannot bid with for the year
    /// it is actually short in, so forward buying waits for the last auction.
    /// </summary>
    [Fact]
    public void A_bot_does_not_buy_forward_before_the_year_s_last_auction()
    {
        Run run = Build(forwardVintageShare: 0.20m);

        Advance(run, TimeSpan.FromMinutes(2));

        run.Markets.Schedule.ForSection(1, 1).Bids.Should().NotContain(bid => bid.Vintage > 1);
    }

    /// <summary>
    /// The share is a schedule, so an auction can offer more than the next vintage. The bot buys
    /// every forward vintage on offer, at the same discount, rather than only the next one.
    /// </summary>
    [Fact]
    public void A_bot_takes_forward_cover_in_every_forward_vintage_on_offer()
    {
        Simulation simulation = TestSimulation.Build(
            forwardVintageShare: 0.20m,
            rules: parameters => parameters with { ForwardVintageShares = [0.20m, 0.10m] });
        TestTimeProvider time = new();
        SimulationRun module = SimulationRun.Create(simulation, time, SimulationBots.Create(simulation));
        BotMarkets markets = new(module.Exchange, module.Otc, module.Auctions);
        module.Clock.Start();

        time.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        module.Advance();

        Auction last = markets.Schedule.ForSection(1, 4);
        last.Lots.Select(lot => lot.Vintage).Should().BeEquivalentTo([1, 2, 3]);
        last.Bids.Where(bid => bid.Vintage > 1).Select(bid => bid.Vintage).Should().BeEquivalentTo([2, 3]);
    }

    [Fact]
    public void A_bot_never_bids_more_than_its_credit_allows()
    {
        Simulation simulation = TestSimulation.Build(capital: 500_000m);
        TestTimeProvider time = new();
        SimulationClock clock = new(simulation, time);
        SimulationBots bots = SimulationBots.Create(simulation);
        BotMarkets markets = SimulationBots.Markets(simulation);
        clock.Start();
        time.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        clock.Advance();

        bots.Act(simulation, clock, _ => markets);

        Auction auction = markets.Schedule.ForSection(1, 1);
        auction.Bids.Should().ContainSingle();
        (auction.Bids[0].Volume * auction.Bids[0].Price).Should().BeLessThanOrEqualTo(500_000m);
    }

    [Fact]
    public void A_bot_buys_allowances_on_the_exchange_when_it_is_short()
    {
        Run run = Build();
        Product vintage1 = Product.Allowance(1);
        run.Simulation.Ledger.Grant(run.Simulation.FindCompany(1), vintage1, 1_000_000m);
        Exchange exchange = run.Markets.Exchange;
        exchange.Place(new OrderRequest(
            run.Simulation.FindUnit(1), vintage1, OrderSide.Sell, OrderKind.Limit, 500_000m, Price: 100m));

        // Late enough for both of the bot's market passes: it quotes early in the year and deals
        // late in it, and only the second pass pays up to take a resting offer.
        Advance(run, TimeSpan.FromMinutes(18));

        exchange.Book(vintage1).Trades.Should().NotBeEmpty("the bot took the offer");
        run.Simulation.FindCompany(3).Units.Should().OnlyContain(unit => run.Simulation.Ledger.Held(unit.Company, vintage1) > 0m);
    }

    [Fact]
    public void A_bot_sells_the_surplus_it_cannot_keep()
    {
        Run run = Build();
        Product vintage1 = Product.Allowance(1);
        Company bot = run.Simulation.FindCompany(3);
        run.Simulation.Ledger.Grant(bot, vintage1, 100_000_000m);
        Exchange exchange = run.Markets.Exchange;
        exchange.Place(new OrderRequest(
            run.Simulation.FindUnit(4), vintage1, OrderSide.Buy, OrderKind.Limit, 5_000_000m, Price: 100m));

        Advance(run, TimeSpan.FromMinutes(18));

        run.Simulation.Journal.Trades.Should().ContainSingle()
            .Which.Seller.Should().BeSameAs(bot);
        run.Simulation.Journal.Trades[0].Product.Should().Be(vintage1);
    }

    [Fact]
    public void A_bot_values_offsets_below_allowances_and_trades_the_ones_it_cannot_use()
    {
        Run run = Build();
        Company seller = run.Simulation.FindCompany(3);
        Company buyer = run.Simulation.FindCompany(1);
        Product offsets = Product.Offset;

        // The bot holds far more offsets than it can ever surrender; the human company needs them.
        run.Simulation.Ledger.Grant(seller, offsets, 50_000_000m);
        foreach (Unit unit in buyer.Units)
        {
            unit.AutoTrade = true;
        }

        SimulationBots bots = SimulationBots.Create(run.Simulation);
        BotMarkets markets = SimulationBots.Markets(run.Simulation, run.Markets.Exchange, run.Markets.Otc, run.Markets.Schedule);

        run.Time.Advance(TimeSpan.FromMinutes(12));
        run.Clock.Advance();
        bots.Act(run.Simulation, run.Clock, _ => markets);

        MarketTrade? offsetTrade = run.Simulation.Journal.Trades.FirstOrDefault(trade => trade.Product.IsOffset);
        offsetTrade.Should().NotBeNull("one bot had spare offsets and another wanted them");
        offsetTrade!.Price.Should().BeLessThan(100m, "offsets are worth less than allowances because they can only cover a share of the obligation");
        offsetTrade.Price.Should().BeGreaterThan(75m, "the discount is bounded at 25% for the softest bot");
    }

    [Fact]
    public void The_same_seed_gives_the_same_bots_the_same_timing()
    {
        Run first = Build(seed: 7);
        Run second = Build(seed: 7);
        Run other = Build(seed: 8);

        first.Bots.Bots.Select(bot => bot.TriggerTime(BotTrigger.Abatement))
            .Should().Equal(second.Bots.Bots.Select(bot => bot.TriggerTime(BotTrigger.Abatement)));
        first.Bots.Bots.Select(bot => bot.TriggerTime(BotTrigger.Trade))
            .Should().NotEqual(other.Bots.Bots.Select(bot => bot.TriggerTime(BotTrigger.Trade)));
    }

    [Fact]
    public void Bots_act_once_per_trigger_and_learn_from_the_market()
    {
        Run run = Build();
        ComplianceBot bot = run.Bots.Bots.Single();
        bot.ExpectedAllowancePrice.Should().Be(100m);

        Advance(run, TimeSpan.FromSeconds(60));
        IReadOnlyList<BotAction> second = Advance(run, TimeSpan.FromSeconds(5));

        second.Should().NotContain(action => action.Trigger == BotTrigger.Abatement, "the abatement turn is once a year");
        bot.ExpectedAllowancePrice.Should().BeGreaterThanOrEqualTo(100m);
    }

    [Fact]
    public void A_bot_does_nothing_while_the_clock_is_not_running()
    {
        Run run = Build();
        run.Clock.Pause();

        run.Bots.Act(run.Simulation, run.Clock, _ => run.Markets).Should().BeEmpty();
    }

    [Fact]
    public void A_human_unit_can_be_left_to_the_owner()
    {
        Run run = Build();
        OtcMarket otc = run.Markets.Otc;

        otc.Pending.Should().BeEmpty();
        run.Simulation.FindUnit(1).AutoTrade.Should().BeFalse();
        run.Bots.Bots.Select(bot => bot.Company.Name).Should().NotContain("Cong ty Dien luc Binh Minh");
    }

    /// <summary>
    /// A shock re-opens the bot's quoting pass, and the second offset buy has to count the
    /// first one still resting on the book: the bot bids for no more offsets than it can
    /// surrender (rule L6). The allowance side is out of scope here.
    /// </summary>
    [Fact]
    public void A_second_offset_buy_counts_the_one_already_resting()
    {
        Run run = Build();
        Company bot = run.Simulation.FindCompany(3);
        decimal usable = run.Simulation.Allocation.BausEmissionsFor(bot, 1) * run.Simulation.Rules.OffsetUsageLimit;

        // By minute four every bot has had its quoting pass (12-20% of the year), and nobody
        // sells offsets, so the first offset bid rests.
        Advance(run, TimeSpan.FromMinutes(4));

        decimal RestingOffsetBuys() => run.Markets.Exchange.Book(Product.Offset).OpenOrders
            .Where(order => ReferenceEquals(order.Company, bot) && order.Side == OrderSide.Buy)
            .Sum(order => order.Remaining);

        RestingOffsetBuys().Should().BeApproximately(usable, 1m, "the first offset bid rests on the book");

        // The regulator moves the collar, which re-opens the quoting pass in the same year.
        run.Module.ChangeCollar(140m, null);
        Advance(run, TimeSpan.FromMinutes(2));

        RestingOffsetBuys().Should().BeLessThanOrEqualTo(
            usable, "a bot bids for no more offsets than it can surrender");
    }

    /// <summary>
    /// The exchange can sit below the auction floor (rule L8): what the bot thinks a tonne is
    /// worth follows the last trade even there, instead of being clamped back up to the floor.
    /// The auction itself still refuses bids outside the collar.
    /// </summary>
    [Fact]
    public void The_price_estimate_follows_the_exchange_below_the_floor()
    {
        Run run = Build();
        ComplianceBot bot = run.Bots.Bots.Single();
        Product vintage1 = Product.Allowance(1);

        // A human sale and a human buy cross inside the band but below the floor, printing a
        // trade at the resting price of 91.
        run.Simulation.Ledger.Grant(run.Simulation.FindCompany(1), vintage1, 1_000_000m);
        Exchange exchange = run.Markets.Exchange;
        exchange.Place(new OrderRequest(
            run.Simulation.FindUnit(1), vintage1, OrderSide.Sell, OrderKind.Limit, 10_000m, Price: 91m));
        exchange.Place(new OrderRequest(
            run.Simulation.FindUnit(4), vintage1, OrderSide.Buy, OrderKind.Limit, 10_000m, Price: 95m));

        Advance(run, TimeSpan.FromSeconds(30));

        bot.ExpectedAllowancePrice.Should().Be(
            91m, "the bot values a tonne at what the market just paid, even below the auction floor");
    }
}
