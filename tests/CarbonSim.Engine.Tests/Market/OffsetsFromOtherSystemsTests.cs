using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Run;
using FluentAssertions;

namespace CarbonSim.Engine.Tests.Market;

/// <summary>
/// Offsets issued in one trading system, surrendered in another (C6). A system may count them only up
/// to its own share of the obligation, they never displace the company's own offsets, and the system
/// report says how much of what was surrendered came from elsewhere.
/// </summary>
public sealed class OffsetsFromOtherSystemsTests
{
    [Fact]
    public void Offsets_from_another_system_are_refused_when_the_systems_limit_is_zero()
    {
        Room room = Room.Build(limit: 0m);
        room.GiveForeignOffsets(200_000m);

        SurrenderPlan plan = room.NorthCompliance.Plan(room.NorthCompany, 1);

        plan.Offsets.Should().Be(0m);
        plan.OffsetsAvailable.Should().Be(0m);
        plan.OffsetsFromOtherSystems.Should().Be(0m);
    }

    [Fact]
    public void Offsets_from_another_system_are_usable_up_to_the_systems_share_of_the_obligation()
    {
        Room room = Room.Build(limit: 0.05m);
        room.GiveForeignOffsets(200_000m);

        SurrenderPlan plan = room.NorthCompliance.Plan(room.NorthCompany, 1);
        decimal obligation = room.NorthCompliance.Plan(room.NorthCompany, 1).Obligation;
        decimal cap = Math.Round(obligation * 0.05m, 0, MidpointRounding.AwayFromZero);

        plan.OffsetsAvailable.Should().Be(cap);
        plan.OffsetsFromOtherSystems.Should().Be(cap);
        plan.Offsets.Should().Be(cap);
    }

    [Fact]
    public void A_companys_own_offsets_are_spent_before_the_ones_from_elsewhere()
    {
        Room room = Room.Build(limit: 0.05m);
        room.GiveOwnOffsets(150_000m);
        room.GiveForeignOffsets(200_000m);

        SurrenderPlan plan = room.NorthCompliance.Plan(room.NorthCompany, 1);

        // The usage limit is ten per cent of the two million tonnes (200,000). The own pool fills
        // 150,000 of it and the foreign pool only the 50,000 left, well inside its own 5% share.
        plan.Offsets.Should().Be(200_000m);
        plan.OffsetsFromOtherSystems.Should().Be(50_000m);
    }

    [Fact]
    public void The_year_end_records_how_much_of_the_surrender_came_from_elsewhere()
    {
        Room room = Room.Build(limit: 1m);
        room.GiveForeignOffsets(300_000m);

        CompanyCompliance result = room.NorthCompliance.Reconcile(room.NorthCompany, 1);

        result.OffsetsSurrendered.Should().BeGreaterThan(0m);
        result.OffsetsFromOtherSystems.Should().Be(result.OffsetsSurrendered);
    }

    [Fact]
    public void The_system_report_splits_the_offsets_and_prices_the_other_systems()
    {
        Room room = Room.Build(limit: 0.5m);
        room.GiveForeignOffsets(300_000m);
        room.NorthCompliance.Reconcile(room.NorthCompany, 1);

        SystemReport report = SystemReport.For(room.Simulation.ScopeFor(room.North), 1);

        report.ThisYear.OffsetsSurrendered.Should().BeGreaterThan(0m);
        report.ThisYear.OffsetsFromOtherSystems.Should().Be(report.ThisYear.OffsetsSurrendered);
        report.ThisYear.OffsetsFromThisSystem.Should().Be(0m);
        report.ThisYear.AverageOffsetPriceThisSystem.Should().Be(0m);
        report.ThisYear.AverageOffsetPriceOtherSystems.Should().Be(0m, "the south system has not traded an offset");
    }

    private sealed class Room
    {
        private Room(Simulation simulation, TradingSystem north, TradingSystem south, Company northCompany, Company southCompany)
        {
            Simulation = simulation;
            North = north;
            South = south;
            NorthCompany = northCompany;
            SouthCompany = southCompany;
        }

        public Simulation Simulation { get; }

        public TradingSystem North { get; }

        public TradingSystem South { get; }

        public Company NorthCompany { get; }

        public Company SouthCompany { get; }

        public ComplianceRegister NorthCompliance => Simulation.ScopeFor(North).Compliance;

        public static Room Build(decimal limit)
        {
            Sector power = new("Power", 1m, TestSimulation.PowerMenu);
            Sector cement = new("Cement", 1m, TestSimulation.CementMenu);

            Player human = new(1, "Nguyen Van A", PlayerKind.Human);
            Player second = new(2, "Tran Thi B", PlayerKind.Human);

            Company northCompany = new(1, "Northern Power", power, human, 1_000_000_000m);
            Company southCompany = new(2, "Southern Cement", cement, second, 1_000_000_000m);

            northCompany.AddUnit(new Unit(1, "North Unit", northCompany, 2_000_000m, AbatementMenu.For(power, 2_000_000m), 80_000_000m));
            southCompany.AddUnit(new Unit(2, "South Unit", southCompany, 5_500_000m, AbatementMenu.For(cement, 5_500_000m), 220_000_000m));

            TradingSystem north = new(
                1,
                "North ETS",
                TestSimulation.Parameters() with { Cap = 4_000_000m, OffsetsFromOtherSystemsLimit = limit },
                [power],
                [northCompany]);
            TradingSystem south = new(
                2,
                "South ETS",
                TestSimulation.Parameters() with { Cap = 6_000_000m },
                [cement],
                [southCompany]);

            Simulation simulation = Simulation.Create("Two systems", 5, [north, south], [human, second]);

            return new Room(simulation, north, south, northCompany, southCompany);
        }

        public void GiveForeignOffsets(decimal volume) =>
            Simulation.ScopeFor(North).Ledger.GrantOffsetsFrom(NorthCompany, South, volume);

        public void GiveOwnOffsets(decimal volume) =>
            Simulation.ScopeFor(North).Ledger.Grant(NorthCompany, Product.Offset, volume);
    }
}
