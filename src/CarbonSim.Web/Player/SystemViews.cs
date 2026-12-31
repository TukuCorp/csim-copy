using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Simulations;

namespace CarbonSim.Web.Player;

/// <summary>What every company of a trading system reads alike: the run's summary, its counterparties, ranking and totals.</summary>
internal static class SystemViews
{
    public static RunSummary Summarise(HostedRun run)
    {
        Simulation simulation = run.Simulation;
        Parameters parameters = simulation.ClockRules;

        return new RunSummary(
            simulation.Id,
            simulation.Name,
            simulation.State.ToString(),
            RunViews.YearOf(simulation),
            parameters.Years,
            simulation.Companies.Count,
            simulation.Companies.Count(company => company.Owner.Kind == PlayerKind.Human),
            simulation.Units.Count,
            parameters.AuctionsPerYear,
            parameters.YearLength,
            parameters.Cap,
            parameters.FreeAllocationShare,
            parameters.OffsetUsageLimit,
            parameters.BankingLimit,
            parameters.AuctionFloorPrice,
            parameters.AuctionCeilingPrice,
            parameters.TradingOpenShareOfYear);
    }

    public static IReadOnlyList<CounterpartyView> BuildCounterparties(HostedRun run, ISystemScope books, Company company)
    {
        // The roster of other units is the same for everyone, so it is sorted once per change and
        // each player only filters out their own company from it.
        IReadOnlyList<CounterpartyView> all = run.Shared(
            $"counterparties:{books.TradingSystem.Id}",
            () => (IReadOnlyList<CounterpartyView>)
            [
                .. run.ScopeFor(company.System).Units
                    // OTC is between people: a bot never answers an offer, and the market refuses one to it.
                    .Where(unit => unit.Company.Owner.Kind == PlayerKind.Human)
                    .OrderBy(unit => unit.Company.Sector.Name, StringComparer.CurrentCulture)
                    .ThenBy(unit => unit.Company.Name, StringComparer.CurrentCulture)
                    .ThenBy(unit => unit.Id)
                    .Select(unit => new CounterpartyView(
                        unit.Id,
                        unit.Name,
                        unit.Company.Name,
                        unit.Sector.Name,
                        unit.Company.Owner.Kind == PlayerKind.Ai)),
            ]);

        return [.. all.Where(candidate => !string.Equals(candidate.CompanyName, company.Name, StringComparison.Ordinal))];
    }

    /// <summary>The ranking over one year, or over the whole exercise when no year is named.</summary>
    public static List<LeaderboardRow> BuildLeaderboard(HostedRun run, ISystemScope books, Company company, int? year = null)
    {
        // The ranking touches every company in the run, so it is built once per change and shared;
        // only the "is this mine" flag is per player, and that is set as the rows are handed out.
        IReadOnlyList<LeaderboardEntry> ranked = run.Shared(
            $"leaderboard:{books.TradingSystem.Id}:{year}",
            () => (IReadOnlyList<LeaderboardEntry>)(year is { } one ? Leaderboard.RankYear(books, one) : Leaderboard.Rank(books)));

        return
        [
            .. ranked.Select(entry => new LeaderboardRow(
                entry.Rank,
                entry.Company.Name,
                string.Join(", ", entry.Company.Units.Select(unit => unit.Name)),
                entry.Company.Owner.Name,
                entry.OverallCostOfCompliance,
                entry.OverallMarginalCostOfCompliance,
                entry.FinalPosition,
                entry.IsAutomated,
                ReferenceEquals(entry.Company, company))
            {
                Sector = entry.Company.Sector.Name,
                Penalties = entry.Penalties,
            }),
        ];
    }

    public static SystemInfoView BuildSystemInfo(
        ISystemScope simulation,
        Parameters parameters,
        int year,
        bool started)
    {
        SystemReport? report = started ? SystemReport.For(simulation, year) : null;
        SystemTotals thisYear = report?.ThisYear ?? SystemTotals.Empty;
        SystemTotals toDate = report?.ToDate ?? SystemTotals.Empty;

        List<SectorView> sectors =
        [
            .. simulation.Sectors.Select(sector => new SectorView(
                sector.Name,
                sector.EmissionShare,
                simulation.Units.Count(unit => string.Equals(unit.Sector.Name, sector.Name, StringComparison.Ordinal)),
                started
                    ? simulation.Units
                        .Where(unit => string.Equals(unit.Sector.Name, sector.Name, StringComparison.Ordinal))
                        .Sum(unit => simulation.Allocation.FreeAllocationFor(unit, year))
                    : 0m)
            {
                IntensityBenchmark = sector.IntensityBenchmark,
            }),
        ];

        List<HoldingView> reserve = RunViews.Reserve(simulation);

        return new SystemInfoView(
            simulation.TradingSystem.Name,
            parameters.Cap,
            parameters.AnnualCapReductionRate,
            // This year's share, which a phase-out schedule moves year by year.
            parameters.FreeAllocationShareFor(Math.Max(year, 1)),
            parameters.OffsetUsageLimit,
            parameters.BankingLimit,
            parameters.PenaltyPerTonne,
            parameters.PenaltyAllowanceDebit,
            parameters.AuctionFloorPrice,
            parameters.AuctionCeilingPrice,
            parameters.AuctionsPerYear,
            parameters.YearLength,
            parameters.AuctionDuration,
            parameters.TradingOpenShareOfYear,
            parameters.VolatilityBand,
            parameters.OverdraftInterestRate,
            parameters.GovernmentReserveToAuctionPercent,
            parameters.ForwardVintageShare,
            sectors,
            thisYear,
            toDate,
            simulation.Government.Revenue,
            reserve)
        {
            TotalOffsetsAvailable = report?.TotalOffsetsAvailable ?? 0m,
            CarbonPenaltyMultiplier = parameters.CarbonPenaltyMultiplier,
            MarketOrderVariationLimit = parameters.MarketOrderVariationLimit,
            EmissionVariationRange = parameters.EmissionVariationRange,
            ExchangeAccess = parameters.ExchangeAccess,
            OtcAccess = parameters.OtcAccess,
            LeaderboardVisible = parameters.LeaderboardVisible,
            AiTradeAssistance = parameters.AiTradeAssistance,
            UnlimitedBudget = parameters.UnlimitedBudget,
            AutomaticBanking = parameters.AutomaticBanking,
            CurrencyCode = parameters.CurrencyCode,
            CurrencySymbol = parameters.CurrencySymbol,
            OffsetCarryOverLimit = parameters.OffsetCarryOverLimit,
            ReserveWithheldThisYear = report?.ReserveWithheldThisYear ?? 0m,
            ReserveWithheldToDate = report?.ReserveWithheldToDate ?? 0m,
            GovernmentReservePercent = parameters.GovernmentReservePercent,
        };
    }
}
