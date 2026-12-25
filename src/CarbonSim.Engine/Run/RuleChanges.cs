using CarbonSim.Engine.Allocation;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Market;

namespace CarbonSim.Engine.Run;

/// <summary>
/// The administrator's changes to the rules of a run that is under way. A change is made to every
/// trading system, and everything is checked in all of them before anything moves in one, so a
/// refused change leaves the whole exercise as it was. The revision moves so the bots re-plan.
/// </summary>
internal static class RuleChanges
{
    /// <summary>
    /// Moves the collar and releases the bids the new one cannot hold. The prices reported are the last
    /// system's, because the feed announces one collar; the bids are every system's.
    /// </summary>
    public static CollarChange Collar(Simulation simulation, IReadOnlyList<SystemMarkets> systems, decimal? floor, decimal? ceiling)
    {
        foreach (Parameters rules in systems.Select(markets => markets.Scope.Rules))
        {
            decimal newFloor = floor ?? rules.AuctionFloorPrice;
            decimal newCeiling = ceiling ?? rules.AuctionCeilingPrice;

            if (newFloor <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(floor), newFloor, "An auction floor has to be greater than zero.");
            }

            if (newCeiling <= newFloor)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(ceiling),
                    newCeiling,
                    $"The ceiling ({newCeiling}) has to be above the floor ({newFloor}).");
            }
        }

        Parameters last = systems[^1].Scope.Rules;
        decimal oldFloor = last.AuctionFloorPrice;
        decimal oldCeiling = last.AuctionCeilingPrice;
        List<ReleasedBid> released = [];

        foreach (SystemMarkets markets in systems)
        {
            Parameters rules = markets.Scope.Rules;
            rules.AuctionFloorPrice = floor ?? rules.AuctionFloorPrice;
            rules.AuctionCeilingPrice = ceiling ?? rules.AuctionCeilingPrice;

            // The auction's own book follows the collar too: a bid the new band cannot hold comes off it,
            // with the money back to the company, so nothing is left resting that could not be cleared.
            foreach (Auction auction in markets.Auctions.Auctions.Where(auction => !auction.IsCleared))
            {
                released.AddRange(auction.ReleaseOutsideTheCollar().Select(bid => new ReleasedBid(auction.Year, auction.Sequence, bid)));
            }
        }

        simulation.RulesRevision++;

        return new CollarChange(simulation.CurrentYear, oldFloor, last.AuctionFloorPrice, oldCeiling, last.AuctionCeilingPrice, released);
    }

    /// <summary>The offset usage limit, the banking limit and the cash penalty; a null leaves that rule as it is.</summary>
    public static void Compliance(
        Simulation simulation,
        IReadOnlyList<SystemMarkets> systems,
        decimal? offsetUsageLimit,
        decimal? bankingLimit,
        decimal? penaltyPerTonne)
    {
        if (offsetUsageLimit is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(offsetUsageLimit), offsetUsageLimit, "The offset usage limit is a share of the obligation, between 0 and 1.");
        }

        if (bankingLimit is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(bankingLimit), bankingLimit, "The banking limit is a share of the obligation, between 0 and 1.");
        }

        if (penaltyPerTonne is < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(penaltyPerTonne), penaltyPerTonne, "A penalty cannot be negative.");
        }

        foreach (Parameters rules in systems.Select(markets => markets.Scope.Rules))
        {
            rules.OffsetUsageLimit = offsetUsageLimit ?? rules.OffsetUsageLimit;
            rules.BankingLimit = bankingLimit ?? rules.BankingLimit;
            rules.PenaltyPerTonne = penaltyPerTonne ?? rules.PenaltyPerTonne;
        }

        simulation.RulesRevision++;
    }

    /// <summary>
    /// The years not yet granted (K6): a new cap for the first of them and a new yearly reduction from
    /// it, a new free share, a sector's growth band, and the offset supply scaled. The plan of those
    /// years is worked out again, the government's reserve follows the change in what each year has to
    /// auction, and those years' auctions are laid out again; what the auctions before them already sold
    /// forward stays sold. A growth band reaches the systems that have its sector.
    /// </summary>
    public static void FutureYears(Simulation simulation, IReadOnlyList<SystemMarkets> systems, FutureYearChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (change.Cap is <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.Cap, "A cap has to be greater than zero.");
        }

        if (change.AnnualCapReductionRate is < 0m or >= 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.AnnualCapReductionRate, "The cap reduction is a share of the cap, at least 0 and below 1.");
        }

        if (change.FreeAllocationShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.FreeAllocationShare, "The free share is a share of the cap, between 0 and 1.");
        }

        if (change.OffsetSupplyFactor is < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(change), change.OffsetSupplyFactor, "The offset supply cannot be scaled below zero.");
        }

        foreach (SectorBausGrowth growth in change.Growth)
        {
            if (simulation.Sectors.All(sector => sector.Name != growth.Sector) || growth.MinAnnualRate <= -1m || growth.MinAnnualRate > growth.MaxAnnualRate)
            {
                throw new ArgumentOutOfRangeException(nameof(change), growth.Sector, "A growth band needs a sector of this exercise and a minimum above -100% and no higher than its maximum.");
            }
        }

        int fromYear = simulation.CurrentYear + 1;

        if (simulation.State == SimulationState.GameEnded || systems.Any(markets => fromYear > markets.Scope.Rules.Years))
        {
            throw new InvalidOperationException("Every year of the simulation has been granted; there is no later year to change.");
        }

        List<Action> relays = change.Cap is null && change.AnnualCapReductionRate is null && change.FreeAllocationShare is null
            ? []
            : [.. systems.Select(markets => PlanCap(markets, change, fromYear))];

        relays.ForEach(relay => relay());

        foreach (ISystemScope scope in systems.Select(markets => markets.Scope))
        {
            foreach (SectorBausGrowth growth in change.Growth)
            {
                Parameters rules = scope.Rules;
                rules.BausGrowthBySector = [.. rules.BausGrowthBySector.Select(band => band.Sector == growth.Sector ? growth : band)];

                // Drawn in unit id order from the run's stream, as the plan's first draw was.
                foreach (Unit unit in scope.Units.Where(unit => unit.Sector.Name == growth.Sector).OrderBy(unit => unit.Id))
                {
                    scope.Allocation.ChangeGrowth(unit, fromYear, simulation.Random.NextDecimal(growth.MinAnnualRate, growth.MaxAnnualRate));
                }
            }

            if (change.OffsetSupplyFactor is { } factor)
            {
                scope.Allocation.ScaleOffsetSupply(fromYear, factor);
            }
        }

        simulation.RulesRevision++;
    }

    /// <summary>
    /// Works out one system's new caps and auctions on a copy of its rules, and hands back what puts them
    /// in place: a change the auctions cannot honour throws here, before any system has moved.
    /// </summary>
    private static Action PlanCap(SystemMarkets markets, FutureYearChange change, int fromYear)
    {
        ISystemScope scope = markets.Scope;
        Parameters rules = scope.Rules;
        AllocationPlan plan = scope.Allocation;
        IReadOnlyList<int> later = [.. plan.Years.Where(year => year >= fromYear)];

        Parameters next = rules with { };
        next.AnnualCapReductionRate = change.AnnualCapReductionRate ?? rules.AnnualCapReductionRate;

        if (change.FreeAllocationShare is { } share)
        {
            next.FreeAllocationShareByYear = [.. plan.Years.Select(year => year < fromYear ? rules.FreeAllocationShareFor(year) : share)];
        }

        decimal fromCap = change.Cap ?? plan.CapForYear(fromYear);
        Dictionary<int, decimal> volumes = later.ToDictionary(
            year => year,
            year =>
            {
                decimal cap = AllocationPlan.CapOnPath(next, fromCap, fromYear, year);

                return cap - AllocationPlan.FreeCakeFor(scope, next, year, cap);
            });
        IReadOnlyList<AuctionSchedule.PlannedAuction> lots = markets.Auctions.PlanFrom(fromYear, year => volumes[year]);
        Dictionary<int, decimal> before = later.ToDictionary(year => year, plan.AuctionableVolumeForYear);

        return () =>
        {
            rules.AnnualCapReductionRate = next.AnnualCapReductionRate;
            rules.FreeAllocationShareByYear = next.FreeAllocationShareByYear;
            plan.LayOutYears(scope, fromYear, fromCap);

            foreach (int year in later)
            {
                scope.Government.Reissue(year, plan.AuctionableVolumeForYear(year) - before[year]);
            }

            markets.Auctions.Relay(fromYear, lots);
        };
    }
}
