using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Clock;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Exchange;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// Several trading systems under one clock. Each system has its own cap, aerials, ledger, government,
/// order book and OTC desk, and a company can only reach its own: the point of the feature is that two
/// systems never share a tonne, a bid or a book, while the clock that plays them is one.
/// </summary>
public sealed class MultipleSystemTests
{
    private const decimal NorthCap = 4_000_000m;
    private const decimal SouthCap = 6_000_000m;

    [Fact]
    public void Each_system_clears_its_own_auction_and_pays_its_own_government()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        room.Bid(run, room.NorthCompany, 150m, 100_000m);
        room.Bid(run, room.SouthCompany, 210m, 60_000m);

        room.CloseFirstWindow(run);

        Auction north = run.MarketsFor(room.North).Auctions.ForSection(1, 1);
        Auction south = run.MarketsFor(room.South).Auctions.ForSection(1, 1);

        north.IsCleared.Should().BeTrue();
        south.IsCleared.Should().BeTrue();
        // North's whole lot sells, so it clears at its own bid; South's lot is only part sold, so it
        // clears at South's own floor. Two systems, two floors, and neither reads the other's.
        north.Results.Should().ContainSingle().Which.ClearingPrice.Should().Be(150m);
        south.Results.Should().ContainSingle().Which.ClearingPrice.Should().Be(180m);

        room.Simulation.ScopeFor(room.North).Government.Revenue.Should().Be(150m * 100_000m);
        room.Simulation.ScopeFor(room.South).Government.Revenue.Should().Be(180m * 60_000m);

        // Each winner is holding its own system's vintage and nothing of the other's.
        room.Simulation.ScopeFor(room.North).Ledger.Available(room.NorthCompany, Product.Allowance(1))
            .Should().Be(room.Simulation.ScopeFor(room.North).Allocation.FreeAllocationFor(room.NorthCompany, 1) + 100_000m);
        room.Simulation.ScopeFor(room.South).Ledger.Available(room.SouthCompany, Product.Allowance(1))
            .Should().Be(room.Simulation.ScopeFor(room.South).Allocation.FreeAllocationFor(room.SouthCompany, 1) + 60_000m);
    }

    [Fact]
    public void Each_system_grants_its_own_allocation_and_keeps_its_own_ledger()
    {
        Room room = Room.Build();
        room.Start();

        TradingSystemScope north = room.Simulation.ScopeFor(room.North);
        TradingSystemScope south = room.Simulation.ScopeFor(room.South);

        north.Allocation.CapForYear(1).Should().Be(NorthCap);
        south.Allocation.CapForYear(1).Should().Be(SouthCap);

        decimal northAllocated = north.Ledger.Available(room.NorthCompany, Product.Allowance(1));
        decimal southAllocated = south.Ledger.Available(room.SouthCompany, Product.Allowance(1));

        northAllocated.Should().Be(north.Allocation.FreeAllocationFor(room.NorthCompany, 1));
        southAllocated.Should().Be(south.Allocation.FreeAllocationFor(room.SouthCompany, 1));
        northAllocated.Should().NotBe(southAllocated);

        north.Ledger.Available(room.SouthCompany, Product.Allowance(1)).Should().Be(0m);
    }

    [Fact]
    public void An_order_on_one_systems_book_never_reaches_the_other()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        run.PlaceOrder(new OrderRequest(
            room.NorthCompany.Units[0],
            Product.Allowance(1),
            OrderSide.Buy,
            OrderKind.Limit,
            10_000m,
            Price: 110m,
            StopPrice: null,
            FillPolicy.AllowPartial));

        OrderBook northBook = run.MarketsFor(room.North).Exchange.Book(Product.Allowance(1));

        northBook.OpenOrders.Should().ContainSingle();
        run.MarketsFor(room.South).Exchange.Products.Should().NotContain(Product.Allowance(1));
    }

    [Fact]
    public void An_offer_cannot_cross_systems()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        Action send = () => run.SendOffer(
            room.NorthCompany.Units[0],
            room.SouthCompany.Units[0],
            Product.Allowance(1),
            110m,
            1_000m);

        send.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void A_company_reads_its_own_system_and_the_run_refuses_a_single_answer()
    {
        Room room = Room.Build();

        room.NorthCompany.System.Should().BeSameAs(room.North);
        room.NorthCompany.Units[0].System.Should().BeSameAs(room.North);
        room.Simulation.ScopeOf(room.SouthCompany).TradingSystem.Should().BeSameAs(room.South);

        Action read = () => _ = room.Simulation.Allocation;
        read.Should().Throw<InvalidOperationException>().WithMessage("*trading systems*");
    }

    [Fact]
    public void Each_system_reconciles_its_own_year()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        // The north company is short of its own obligation and the south is long of its, so a shared
        // ledger would settle one against the other; separate books must not.
        TradingSystemScope north = room.Simulation.ScopeFor(room.North);
        TradingSystemScope south = room.Simulation.ScopeFor(room.South);

        north.Compliance.Reconcile(1);
        south.Compliance.Reconcile(1);

        north.Compliance.Results.Should().OnlyContain(result => ReferenceEquals(result.Company, room.NorthCompany));
        south.Compliance.Results.Should().OnlyContain(result => ReferenceEquals(result.Company, room.SouthCompany));
        south.Compliance.Results.Should().NotContain(result => ReferenceEquals(result.Company, room.NorthCompany));
    }

    [Fact]
    public void A_collar_one_system_cannot_take_moves_no_system()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        // A 170 ceiling fits the north's floor of 100 and not the south's of 180.
        Action change = () => run.ChangeCollar(null, 170m);

        change.Should().Throw<ArgumentOutOfRangeException>();
        room.North.Parameters.AuctionCeilingPrice.Should().Be(300m, "the change was refused, so nothing moved");
    }

    [Fact]
    public void A_collar_change_reports_the_bids_it_released_in_every_system()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();
        room.Bid(run, room.NorthCompany, 150m, 100_000m);
        room.Bid(run, room.SouthCompany, 210m, 60_000m);

        CollarChange change = run.ChangeCollar(250m, null).Collar!;

        change.BidsReleased.Select(released => released.Bid.Unit.Company).Should().BeEquivalentTo([room.NorthCompany, room.SouthCompany]);
    }

    [Fact]
    public void A_growth_band_for_a_sector_of_one_system_leaves_the_others_as_they_were()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();

        run.ChangeFutureYears(new FutureYearChange { Growth = [new SectorBausGrowth("Cement", 0.5m, 0.5m)] });

        TradingSystemScope south = room.Simulation.ScopeFor(room.South);
        south.Allocation.BausEmissionsFor(room.SouthCompany, 2).Should().Be(south.Allocation.BausEmissionsFor(room.SouthCompany, 1) * 1.5m);

        Action unknown = () => run.ChangeFutureYears(new FutureYearChange { Cap = 1_000m, Growth = [new SectorBausGrowth("Paper", 0m, 0m)] });

        unknown.Should().Throw<ArgumentOutOfRangeException>("no system has that sector");
        room.Simulation.ScopeFor(room.North).Allocation.CapForYear(2).Should().NotBe(1_000m);
    }

    [Fact]
    public void A_free_share_one_system_cannot_honour_moves_no_system()
    {
        // The south has already sold part of its later years forward, so it cannot give them all away.
        Room room = Room.Build(southForwardShare: 0.20m);
        SimulationRun run = room.Start();
        AllocationPlan north = room.Simulation.ScopeFor(room.North).Allocation;
        decimal granted = north.FreeAllocationFor(room.NorthCompany, 2);

        Action change = () => run.ChangeFutureYears(new FutureYearChange { FreeAllocationShare = 1m });

        change.Should().Throw<InvalidOperationException>();
        north.FreeAllocationFor(room.NorthCompany, 2).Should().Be(granted, "the change was refused, so nothing moved");
    }

    [Fact]
    public void A_halt_the_clock_reaches_is_announced_once_for_the_whole_exercise()
    {
        Room room = Room.Build();
        SimulationRun run = room.Start();
        run.RequestHalt(TimeSpan.FromMinutes(3));

        room.CloseFirstWindow(run).Notices.Should().ContainSingle(notice => notice.Kind == ClockEventKind.TradingHalted);
    }

    /// <summary>
    /// Two systems and their companies, built hand-made so the test reads as the shape it is testing:
    /// north is small, expensive and short; south is large, cheap and slightly long.
    /// </summary>
    private sealed class Room
    {
        private readonly TestTimeProvider _time;

        private Room(
            Simulation simulation,
            TradingSystem north,
            TradingSystem south,
            Company northCompany,
            Company southCompany,
            TestTimeProvider time)
        {
            Simulation = simulation;
            North = north;
            South = south;
            NorthCompany = northCompany;
            SouthCompany = southCompany;
            _time = time;
        }

        public Simulation Simulation { get; }

        public TradingSystem North { get; }

        public TradingSystem South { get; }

        public Company NorthCompany { get; }

        public Company SouthCompany { get; }

        public static Room Build(decimal southForwardShare = 0m)
        {
            Sector power = new("Power", 1m, TestSimulation.PowerMenu);
            Sector cement = new("Cement", 1m, TestSimulation.CementMenu);

            Player human = new(1, "Nguyen Van A", PlayerKind.Human);
            Player second = new(2, "Tran Thi B", PlayerKind.Human);

            Company northCompany = new(1, "Northern Power", power, human, 1_000_000_000m);
            Company southCompany = new(2, "Southern Cement", cement, second, 1_000_000_000m);

            northCompany.AddUnit(new Unit(
                1,
                "North Unit",
                northCompany,
                2_000_000m,
                AbatementMenu.For(power, 2_000_000m),
                80_000_000m));
            southCompany.AddUnit(new Unit(
                2,
                "South Unit",
                southCompany,
                5_500_000m,
                AbatementMenu.For(cement, 5_500_000m),
                220_000_000m));

            Parameters northRules = TestSimulation.Parameters() with
            {
                Cap = NorthCap,
                AuctionFloorPrice = 100m,
                AuctionCeilingPrice = 300m,
            };

            Parameters southRules = TestSimulation.Parameters() with
            {
                Cap = SouthCap,
                ForwardVintageShare = southForwardShare,
                AuctionFloorPrice = 180m,
                AuctionCeilingPrice = 400m,
            };

            TradingSystem north = new(1, "North ETS", northRules, [power], [northCompany]);
            TradingSystem south = new(2, "South ETS", southRules, [cement], [southCompany]);

            return new Room(
                Simulation.Create("Two systems", 7, [north, south], [human, second]),
                north,
                south,
                northCompany,
                southCompany,
                new TestTimeProvider());
        }

        public SimulationRun Start()
        {
            SimulationRun run = SimulationRun.Create(Simulation, _time);
            run.Start();

            return run;
        }

        public void Bid(SimulationRun run, Company company, decimal price, decimal volume) =>
            run.Bid(company.Units[0], 1, price, volume);

        public RunResult CloseFirstWindow(SimulationRun run)
        {
            _time.Advance(TimeSpan.FromMinutes(3));

            return run.Advance();
        }
    }
}
