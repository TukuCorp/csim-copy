using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Compliance;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;
using CarbonSim.Engine.Reporting;

namespace CarbonSim.Web.Player;

/// <summary>What one company holds, owes, earns and can do about it, as its own screens show it.</summary>
internal static class CompanyViews
{
    /// <summary>
    /// Each unit's own share of the company's holdings, with the obligation that share is measured
    /// against. A company with one unit has no second unit to move anything to, so its card and the
    /// transfer form are left out, as the original's Company Management only offers them between a
    /// company's units.
    /// </summary>
    public static IReadOnlyList<UnitHoldingView> BuildUnitHoldings(
        ISystemScope simulation,
        Standing standing,
        Company company,
        int year,
        IReadOnlyList<ProductView> tradable,
        bool started)
    {
        if (!started || company.Units.Count < 2)
        {
            return [];
        }

        return
        [
            .. company.Units.Select(unit => new UnitHoldingView(
                unit.Id,
                unit.Name,
                standing.Emissions(unit, year),
                [
                    .. tradable
                        .Where(product => simulation.Allotments.Allotted(unit, MarketViews.ToProduct(product)) > 0m)
                        .Select(product => new HoldingView(
                            product,
                            simulation.Allotments.Allotted(unit, MarketViews.ToProduct(product)),
                            0m)),
                ])),
        ];
    }

    public static SurrenderView BuildSurrender(ISystemScope simulation, Standing standing, Company company, int year)
    {
        SurrenderPlan plan = simulation.Compliance.Plan(company, year);

        return new SurrenderView(
            plan.Manual,
            plan.HasInstruction,
            plan.Obligation,
            plan.AllowancesAvailable,
            plan.OffsetsAvailable,
            standing.OffsetLimit(company, year),
            plan.Allowances,
            plan.Offsets,
            plan.ResultingPosition,
            plan.Shortfall,
            plan.EstimatedPenalty,
            simulation.Rules.UnlimitedBanking)
        {
            Bank = plan.Bank,
            Banked = plan.Banked,
        };
    }

    public static FinancialView BuildFinance(ISystemScope simulation, Company company, int year, bool started)
    {
        decimal nop = started ? simulation.Finance.NormalOperatingProfit(company, year) : 0m;
        decimal abatement = started ? simulation.Finance.AbatementNetRevenue(company, year) : 0m;
        decimal netRevenue = started ? simulation.Finance.NetRevenue(company, year) : 0m;

        return new FinancialView(
            company.Capital,
            simulation.Cash.Available(company),
            simulation.Cash.Escrowed(company),
            company.OverdraftLimit,
            simulation.Finance.AvailableOverdraft(company),
            nop,
            abatement,
            nop + abatement,
            netRevenue,
            started ? simulation.Finance.Interest(company, year) : 0m,
            nop + abatement + netRevenue);
    }

    public static ComplianceView BuildCompliance(ISystemScope simulation, Company company, int year, bool started)
    {
        CompanyScore? thisYear = started ? Scoring.ForYear(simulation, company, year) : null;
        CompanyScore overall = Scoring.Overall(simulation, company);
        CompanyCompliance? result = started
            ? simulation.Compliance.Results.FirstOrDefault(candidate => ReferenceEquals(candidate.Company, company) && candidate.Year == year)
            : null;

        return new ComplianceView(
            thisYear?.CostOfCompliance ?? 0m,
            overall.CostOfCompliance,
            thisYear?.MarginalCostOfCompliance ?? 0m,
            overall.MarginalCostOfCompliance,
            thisYear?.Emissions ?? 0m,
            result?.Obligation ?? 0m,
            result?.Covered ?? 0m,
            result?.AllowancesSurrendered ?? 0m,
            result?.Banked ?? 0m,
            result?.Forfeited ?? 0m,
            result?.Shortfall ?? 0m,
            result is not null);
    }

    public static PositionView BuildPosition(
        ISystemScope simulation,
        Standing standing,
        Company company,
        int year,
        bool started)
    {
        decimal free = started ? simulation.Allocation.FreeAllocationFor(company, year) : 0m;
        decimal emissions = started ? standing.Emissions(company, year) : 0m;
        decimal reduction = started ? simulation.Abatements.ReductionsFor(company, year) : 0m;
        decimal held = started ? standing.Held(company, year) : 0m;
        CompanyCompliance? settled = started ? simulation.Compliance.For(company, year) : null;

        // Once the year has been reconciled there is no position left to be in: the obligation was
        // met or was not, and what the company holds is what it carried forward. Showing a fresh
        // forecast gap against the instruments that survived the settlement read as a new
        // shortfall of everything it had just surrendered.
        if (settled is not null)
        {
            return new PositionView(
                free,
                held,
                settled.Obligation,
                reduction,
                settled.Shortfall,
                Settled: true);
        }

        // The shortfall is the one module's answer, never negative: held above emissions is a long
        // position, and a light one is what the year still owes. A screen that subtracted them the
        // other way up would report a long company as though it had a negative obligation.
        return new PositionView(
            free,
            held,
            emissions,
            reduction,
            standing.Shortfall(company, year),
            Settled: false);
    }

    public static List<UnitView> BuildUnits(
        ISystemScope simulation,
        Standing standing,
        Company company,
        int year,
        bool started)
    {
        List<UnitView> units = [];

        foreach (Unit unit in company.Units)
        {
            List<AbatementOpportunityView> opportunities = [];

            for (int index = 0; index < unit.AbatementOptions.Count; index++)
            {
                AbatementOption option = unit.AbatementOptions[index];
                AbatementEconomics horizon = simulation.Abatements.OverSimulation(option, year);

                opportunities.Add(new AbatementOpportunityView(
                    unit.Id,
                    unit.Name,
                    index,
                    option.Code,
                    option.Name,
                    option.UpfrontCost,
                    option.AnnualReduction,
                    option.ImplementationYears,
                    option.LifetimeYears,
                    option.AnnualNetRevenue,
                    option.ForecastRoi ?? 0m,
                    option.NetCostPerTonne,
                    !simulation.Abatements.CanImplement(unit, option, simulation.CurrentYear))
                {
                    SimulationTonnes = horizon.Tonnes,
                    SimulationCostPerTonne = horizon.NetCostPerTonne,
                    SimulationRoi = horizon.ForecastRoi,
                });
            }

            units.Add(new UnitView(
                unit.Id,
                unit.Name,
                unit.Sector.Name,
                unit.BaselineEmissions,
                started ? simulation.Allocation.FreeAllocationFor(unit, year) : 0m,
                started ? standing.Emissions(unit, year) : unit.BaselineEmissions,
                started ? simulation.Abatements.ReductionsFor(unit, year) : 0m,
                unit.NormalOperatingProfit,
                started && simulation.Abatements.IsShutDown(unit, year),
                unit.AutoTrade,
                simulation.Abatements.For(unit).Count,
                opportunities)
            {
                AnnualOutput = unit.AnnualOutput,
            });
        }

        return units;
    }

    /// <summary>
    /// The company's projects, each with its status where the run stands and its phases for the bar.
    /// The status is read at the same point as the bar's marker, so in the year a build finishes the
    /// pill says Building until the build ends, as the bar does.
    /// </summary>
    public static List<AbatementView> BuildAbatements(ISystemScope simulation, Company company, int year, decimal? now)
    {
        List<AbatementView> projects = [];

        foreach (Unit unit in company.Units)
        {
            foreach (ImplementedAbatement project in simulation.Abatements.For(unit))
            {
                projects.Add(new AbatementView(
                    unit.Id,
                    unit.Name,
                    project.Option.Code,
                    project.Option.Name,
                    project.ImplementedIn,
                    project.OperatingFromYear,
                    project.ExpiresAfterYear,
                    (now is { } point ? project.StatusAt(point) : project.StatusIn(year)).ToString(),
                    project.Option.AnnualReduction,
                    project.Option.UpfrontCost)
                {
                    Phases = [.. project.PhasesThrough(simulation.Rules.Years).Select(phase => new AbatementPhaseView(phase.Status.ToString(), phase.From, phase.To))],
                });
            }
        }

        return projects;
    }

    public static List<HoldingView> BuildHoldings(ISystemScope simulation, Company company, IReadOnlyList<ProductView> tradable)
    {
        List<HoldingView> holdings = [];

        foreach (ProductView view in tradable)
        {
            Product product = MarketViews.ToProduct(view);
            decimal available = simulation.Ledger.Available(company, product);
            decimal escrowed = simulation.Ledger.Escrowed(company, product);

            if (available != 0m || escrowed != 0m)
            {
                holdings.Add(new HoldingView(view, available, escrowed));
            }
        }

        return holdings;
    }
}
