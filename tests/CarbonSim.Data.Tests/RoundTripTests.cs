using CarbonSim.Data.Persistence;
using CarbonSim.Engine.Bots;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Market.Otc;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;
using FluentAssertions;

namespace CarbonSim.Data.Tests;

/// <summary>
/// A run that goes into the database and comes back out again has to be the same run. The
/// scenario is the shipped one, the year is played by the same driver the host uses, and what
/// is compared afterwards is what a trainer looks at: the leaderboard, the system report, and
/// the state underneath them.
/// </summary>
public sealed class RoundTripTests
{
    private const string Scenario = "scenarios/vietnam-2024.json";

    [Fact]
    public async Task A_seeded_year_survives_being_saved_and_reloaded()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            run.Simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        RestoredSimulation restored = SimulationSnapshots.Restore(loaded, run.Time);

        LeaderboardDigest(restored.Simulation).Should().Equal(LeaderboardDigest(run.Simulation));
        SystemReport.For(restored.Simulation, 1).Should().BeEquivalentTo(SystemReport.For(run.Simulation, 1));
        LedgerDigest(restored.Simulation).Should().Equal(LedgerDigest(run.Simulation));
        CapitalDigest(restored.Simulation).Should().Equal(CapitalDigest(run.Simulation));
        ComplianceDigest(restored.Simulation).Should().Equal(ComplianceDigest(run.Simulation));

        restored.Clock.State.Should().Be(run.Clock.State);
        restored.Clock.CurrentYear.Should().Be(run.Clock.CurrentYear);
        restored.Clock.ElapsedInYear.Should().Be(run.Clock.ElapsedInYear);
        restored.Simulation.Id.Should().Be(run.Simulation.Id);
        restored.Simulation.Name.Should().Be(run.Simulation.Name);
        restored.Simulation.Units.Should().HaveCount(run.Simulation.Units.Count);
        restored.Simulation.Companies.Should().HaveCount(run.Simulation.Companies.Count);

        // The stream position is part of the state: the next draw after a reload has to be the
        // draw the original would have made, or the two runs drift apart from here on.
        restored.Simulation.Random.NextUInt64().Should().Be(run.Simulation.Random.NextUInt64());
    }

    [Fact]
    public async Task The_whole_state_survives_the_trip_not_just_the_reports()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            run.Simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        RestoredSimulation restored = SimulationSnapshots.Restore(loaded, run.Time);

        SimulationSnapshot recaptured = SimulationSnapshots.Capture(
            restored.Simulation,
            restored.Clock,
            restored.Exchange,
            restored.Otc,
            restored.Auctions,
            restored.Bots);

        // Capturing what was restored has to produce the snapshot that was saved. Collection
        // order is not compared, so this is about the content of every table.
        recaptured.Should().BeEquivalentTo(saved);
    }

    [Fact]
    public async Task The_exercise_ai_difficulty_survives_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with { AiDifficulty = BotDifficulty.Hard },
            },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.TradingSystem.Parameters.AiDifficulty.Should().Be(BotDifficulty.Hard);
    }

    [Fact]
    public async Task A_pending_auto_resume_and_its_wait_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        DateTimeOffset resumeAt = new(2026, 10, 23, 9, 30, 0, TimeSpan.Zero);
        SimulationSnapshot saved = captured with
        {
            Clock = captured.Clock with { ResumeAt = resumeAt, AutoResumeAfterAuction = TimeSpan.FromSeconds(45) },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.Clock.ResumeAt.Should().Be(resumeAt);
        loaded.Clock.AutoResumeAfterAuction.Should().Be(TimeSpan.FromSeconds(45));
    }

    [Fact]
    public async Task Manual_surrender_its_instructions_and_unlimited_banking_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        int companyId = captured.Companies[0].Id;
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with { AutomaticSurrender = false, UnlimitedBanking = true },
            },
            Compliance = captured.Compliance with
            {
                Instructions = [new SurrenderInstructionSnapshot(companyId, 1, 1_250_000m, 40_000m)],
            },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.TradingSystem.Parameters.AutomaticSurrender.Should().BeFalse();
        loaded.TradingSystem.Parameters.UnlimitedBanking.Should().BeTrue();
        loaded.Compliance.Instructions.Should().ContainSingle()
            .Which.Should().Be(new SurrenderInstructionSnapshot(companyId, 1, 1_250_000m, 40_000m));
    }

    [Fact]
    public async Task A_bank_amount_and_the_optional_rules_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        int companyId = captured.Companies[0].Id;
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with
                {
                    CarbonPenaltyMultiplier = 3m,
                    MarketOrderVariationLimit = 0.05m,
                    FreeAllocationShareByYear = [0.9m, 0.85m, 0.8m],
                    EmissionVariationRange = 0.04m,
                },
            },
            Compliance = captured.Compliance with
            {
                Instructions = [new SurrenderInstructionSnapshot(companyId, 1, 1_250_000m, 40_000m, Bank: 300_000m)],
            },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        ParametersSnapshot rules = loaded.TradingSystem.Parameters;

        rules.CarbonPenaltyMultiplier.Should().Be(3m);
        rules.MarketOrderVariationLimit.Should().Be(0.05m);
        rules.FreeAllocationShareByYear.Should().Equal(0.9m, 0.85m, 0.8m);
        rules.EmissionVariationRange.Should().Be(0.04m);
        loaded.Compliance.Instructions.Should().ContainSingle().Which.Bank.Should().Be(300_000m);
    }

    [Fact]
    public async Task The_setup_settings_of_batch_c1_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with
                {
                    LinearCapReduction = true,
                    ForwardVintageShares = [0.2m, 0.1m],
                    AutomaticBanking = false,
                    UnlimitedBudget = true,
                },
            },
            Sectors = [captured.Sectors[0] with { EmissionVariationRange = 0.05m }, .. captured.Sectors.Skip(1)],
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        ParametersSnapshot rules = loaded.TradingSystem.Parameters;

        rules.LinearCapReduction.Should().BeTrue();
        rules.ForwardVintageShares.Should().Equal(0.2m, 0.1m);
        rules.AutomaticBanking.Should().BeFalse();
        rules.UnlimitedBudget.Should().BeTrue();
        loaded.Sectors.Single(sector => sector.Name == captured.Sectors[0].Name).EmissionVariationRange.Should().Be(0.05m);
        loaded.Sectors.Where(sector => sector.Name != captured.Sectors[0].Name).Should().OnlyContain(sector => sector.EmissionVariationRange == null);
    }

    [Fact]
    public async Task A_units_abatement_settings_and_a_project_added_during_the_run_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        Sector sector = run.Simulation.Units[0].Sector;
        run.Module.SetAbatementOption(sector.Name, new AbatementMenu("Z9", "Added in the run", 0.05m, 40m, 0m, 1, 4));
        SimulationSnapshot captured = SimulationSnapshots.Capture(run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            Units = [captured.Units[0] with { MaximumAbatementShare = 0.3m, AllowReimplement = true }, .. captured.Units.Skip(1)],
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.Units[0].MaximumAbatementShare.Should().Be(0.3m);
        loaded.Units[0].AllowReimplement.Should().BeTrue();
        loaded.Units.Skip(1).Should().OnlyContain(unit => unit.MaximumAbatementShare == 1m && !unit.AllowReimplement);
        loaded.Units[0].AbatementOptions[^1].Code.Should().Be("Z9");
        loaded.Sectors.Single(entry => entry.Name == sector.Name).AbatementMenu.Should().Contain(menu => menu.Code == "Z9");
    }

    [Fact]
    public async Task Closed_orders_survive_the_trip_apart_from_the_ones_still_resting()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);
        SimulationSnapshot saved = SimulationSnapshots.Capture(run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);

        saved.Exchange.Books.SelectMany(book => book.ClosedOrders).Should().NotBeEmpty("a played year closes orders");

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.Exchange.Books.SelectMany(book => book.ClosedOrders)
            .Should().BeEquivalentTo(saved.Exchange.Books.SelectMany(book => book.ClosedOrders), options => options.WithStrictOrdering());
        loaded.Exchange.Books.SelectMany(book => book.RestingOrders)
            .Should().BeEquivalentTo(saved.Exchange.Books.SelectMany(book => book.RestingOrders));
        loaded.Exchange.Books.SelectMany(book => book.ClosedOrders).Should().OnlyContain(order => order.Year >= 1, "the year goes with the order");
    }

    [Fact]
    public async Task A_run_without_the_optional_rules_comes_back_without_them()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);

        SimulationSnapshot loaded = await SaveAndLoad(database, SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots));
        ParametersSnapshot rules = loaded.TradingSystem.Parameters;

        rules.CarbonPenaltyMultiplier.Should().Be(0m);
        rules.MarketOrderVariationLimit.Should().BeNull();
        rules.FreeAllocationShareByYear.Should().BeNullOrEmpty();
        rules.EmissionVariationRange.Should().Be(0m);
        rules.LinearCapReduction.Should().BeFalse();
        rules.ForwardVintageShares.Should().BeNullOrEmpty();
        rules.AutomaticBanking.Should().BeTrue();
        rules.UnlimitedBudget.Should().BeFalse();
        rules.OffsetCarryOverLimit.Should().BeNull();
        rules.GovernmentReservePercent.Should().Be(0m);
        rules.CurrencyCode.Should().Be("USD");
        rules.CurrencySymbol.Should().Be("$");
        loaded.Sectors.Should().OnlyContain(sector =>
            sector.IntensityBenchmark == null && sector.AiShare == null && sector.AiDifficulty == null);
        loaded.Units.Should().OnlyContain(unit => unit.AnnualOutput == null);
    }

    [Fact]
    public async Task The_console_batch_g_settings_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with { CurrencyCode = "EUR", CurrencySymbol = "E" },
            },
            Sectors = [captured.Sectors[0] with { IntensityBenchmark = 0.5m, AiShare = 0.25m, AiDifficulty = BotDifficulty.Easy }, .. captured.Sectors.Skip(1)],
            Units = [captured.Units[0] with { AnnualOutput = 1_000_000m }, .. captured.Units.Skip(1)],
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);
        ParametersSnapshot rules = loaded.TradingSystem.Parameters;

        rules.CurrencyCode.Should().Be("EUR");
        rules.CurrencySymbol.Should().Be("E");
        SectorSnapshot sector = loaded.Sectors.Single(entry => entry.Name == captured.Sectors[0].Name);
        sector.IntensityBenchmark.Should().Be(0.5m);
        sector.AiShare.Should().Be(0.25m);
        sector.AiDifficulty.Should().Be(BotDifficulty.Easy);
        loaded.Units[0].AnnualOutput.Should().Be(1_000_000m);
        loaded.Units.Skip(1).Should().OnlyContain(unit => unit.AnnualOutput == null);
    }

    [Fact]
    public async Task The_offset_carry_over_limit_and_the_offsets_it_cancelled_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with { OffsetCarryOverLimit = 1_500_000m },
            },
            Compliance = captured.Compliance with
            {
                Results = [.. captured.Compliance.Results.Select(result => result with { OffsetsForfeited = 123_456m })],
            },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.TradingSystem.Parameters.OffsetCarryOverLimit.Should().Be(1_500_000m);
        loaded.Compliance.Results.Should().NotBeEmpty();
        loaded.Compliance.Results.Should().OnlyContain(result => result.OffsetsForfeited == 123_456m);
    }

    [Fact]
    public async Task The_share_withheld_for_the_government_reserve_survives_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            TradingSystem = captured.TradingSystem with
            {
                Parameters = captured.TradingSystem.Parameters with { GovernmentReservePercent = 0.15m },
            },
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        loaded.TradingSystem.Parameters.GovernmentReservePercent.Should().Be(0.15m);
    }

    [Fact]
    public async Task An_otc_offer_group_and_the_missed_state_survive_the_trip()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        SimulationSnapshot captured = SimulationSnapshots.Capture(
            run.Simulation, run.Clock, run.Exchange, run.Otc, run.Auctions, run.Bots);
        SimulationSnapshot saved = captured with
        {
            Otc = new OtcMarketSnapshot(
            [
                new OtcOfferSnapshot(
                    1,
                    captured.Units[0].Id,
                    captured.Units[1].Id,
                    new ProductSnapshot(ProductKind.Allowance, 1),
                    100m,
                    500m,
                    OtcOfferState.Missed,
                    1,
                    GroupId: 42L),
            ]),
        };

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        OtcOfferSnapshot offer = loaded.Otc.Offers.Should().ContainSingle().Subject;
        offer.GroupId.Should().Be(42L);
        offer.State.Should().Be(OtcOfferState.Missed);
    }

    [Fact]
    public async Task A_restored_run_carries_on_exactly_where_the_original_stopped()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);

        DateTimeOffset captured = run.Time.GetUtcNow();

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            run.Simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);

        SimulationSnapshot loaded = await SaveAndLoad(database, saved);

        // The restored clock carries on from the instant the snapshot was taken, so it gets wall
        // time starting there rather than sharing the original's provider, which is about to move.
        TestTimeProvider restoredTime = new(captured);
        RestoredSimulation restored = SimulationSnapshots.Restore(loaded, restoredTime);

        // Both runs play year two from here, each on its own provider, both starting from the
        // same instant and advancing by the same ticks.
        run.Clock.BeginNextYear();
        restored.Clock.BeginNextYear();
        run.PlayYear();
        TrainingRun.Play(restored, restoredTime);

        LeaderboardDigest(restored.Simulation).Should().Equal(LeaderboardDigest(run.Simulation));
        SystemReport.For(restored.Simulation, 2).Should().BeEquivalentTo(SystemReport.For(run.Simulation, 2));
        LedgerDigest(restored.Simulation).Should().Equal(LedgerDigest(run.Simulation));
    }

    [Fact]
    public async Task Saving_a_run_twice_replaces_the_first_save_rather_than_duplicating_it()
    {
        using SqliteTestDatabase database = new();
        TrainingRun run = TrainingRun.Start(Scenario);
        run.PlayYears(1);

        SimulationSnapshot saved = SimulationSnapshots.Capture(
            run.Simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);

        await using (CarbonSimDbContext context = database.CreateContext())
        {
            EfSimulationRepository repository = new(context);
            await repository.SaveAsync(saved);
        }

        run.Clock.BeginNextYear();
        run.PlayYear();

        SimulationSnapshot later = SimulationSnapshots.Capture(
            run.Simulation,
            run.Clock,
            run.Exchange,
            run.Otc,
            run.Auctions,
            run.Bots);

        await using (CarbonSimDbContext context = database.CreateContext())
        {
            EfSimulationRepository repository = new(context);
            await repository.SaveAsync(later);

            IReadOnlyList<SimulationSummary> summaries = await repository.ListAsync();
            summaries.Should().ContainSingle("a run is one row, however often it is saved");
            summaries[0].CurrentYear.Should().Be(2);
        }

        SimulationSnapshot loaded = await SaveAndLoad(database, later);

        loaded.CurrentYear.Should().Be(2);
        loaded.Journal.Trades.Count.Should().Be(later.Journal.Trades.Count);
        loaded.Cash.Movements.Count.Should().Be(later.Cash.Movements.Count);
    }

    [Fact]
    public async Task Loading_a_run_that_was_never_saved_returns_nothing()
    {
        using SqliteTestDatabase database = new();

        await using CarbonSimDbContext context = database.CreateContext();
        EfSimulationRepository repository = new(context);

        (await repository.LoadAsync(Guid.NewGuid())).Should().BeNull();
        (await repository.ListAsync()).Should().BeEmpty();
        (await repository.DeleteAsync(Guid.NewGuid())).Should().BeFalse();
    }

    private static async Task<SimulationSnapshot> SaveAndLoad(SqliteTestDatabase database, SimulationSnapshot snapshot)
    {
        await using (CarbonSimDbContext context = database.CreateContext())
        {
            EfSimulationRepository repository = new(context);
            await repository.SaveAsync(snapshot);
        }

        await using (CarbonSimDbContext context = database.CreateContext())
        {
            EfSimulationRepository repository = new(context);
            SimulationSnapshot? loaded = await repository.LoadAsync(snapshot.Id);

            loaded.Should().NotBeNull();

            return loaded!;
        }
    }

    /// <summary>
    /// The leaderboard as values rather than text. Decimals are compared as decimals: a value
    /// that survives a database trip keeps its amount but not always its trailing zeros, and
    /// the amount is what a trainer's screen shows and what every later sum uses.
    /// </summary>
    private static List<(int Rank, string Company, decimal Cost, decimal PerTonne, decimal Position, bool Automated)> LeaderboardDigest(
        Simulation simulation)
    {
        return
        [
            .. Leaderboard.Rank(simulation).Select(
                entry => (
                    entry.Rank,
                    entry.Company.Name,
                    entry.OverallCostOfCompliance,
                    entry.OverallMarginalCostOfCompliance,
                    entry.FinalPosition,
                    entry.IsAutomated)),
        ];
    }

    private static List<(string Company, int Vintage, decimal Available, decimal Escrowed)> LedgerDigest(Simulation simulation)
    {
        List<(string, int, decimal, decimal)> lines = [];

        foreach (Company company in simulation.Companies)
        {
            for (int vintage = 1; vintage <= simulation.Allocation.Years.Count; vintage++)
            {
                Product allowance = Product.Allowance(vintage);
                lines.Add((
                    company.Name,
                    vintage,
                    simulation.Ledger.Available(company, allowance),
                    simulation.Ledger.Escrowed(company, allowance)));
            }

            lines.Add((
                company.Name,
                0,
                simulation.Ledger.Available(company, Product.Offset),
                simulation.Ledger.Escrowed(company, Product.Offset)));
        }

        return lines;
    }

    private static List<(string Company, decimal Capital, decimal Escrowed)> CapitalDigest(Simulation simulation)
    {
        return
        [
            .. simulation.Companies.Select(
                company => (company.Name, company.Capital, company.EscrowedCash)),
        ];
    }

    private static List<(int Year, string Company, decimal Obligation, decimal Offsets, decimal Allowances, decimal Banked, decimal Forfeited, decimal Shortfall, decimal Penalty, decimal Debit)> ComplianceDigest(
        Simulation simulation)
    {
        return
        [
            .. simulation.Compliance.Results.Select(
                result => (
                    result.Year,
                    result.Company.Name,
                    result.Obligation,
                    result.OffsetsSurrendered,
                    result.AllowancesSurrendered,
                    result.Banked,
                    result.Forfeited,
                    result.Shortfall,
                    result.PenaltyCash,
                    result.PenaltyAllowanceDebit)),
        ];
    }
}
