using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Randomness;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Allocation;

/// <summary>
/// Everything about how many allowances exist and who gets them, worked out when the
/// simulation is created: the cap for every year, each sector's free cake, each unit's share
/// of it, and the business-as-usual emissions each unit is heading for. A unit's allocation for
/// every year can be shown on day one, exactly as the original promises; only the trainer's
/// modifications for years not yet granted change it afterwards.
/// </summary>
/// <remarks>
/// All quantities are whole tonnes. A year's free cake is split across sectors by emission
/// share, and each sector's cake across its units by baseline emissions, both using largest
/// remainders so nothing is invented or lost to rounding at either step; ties go to the lower
/// sector position or unit id, which keeps runs reproducible.
/// </remarks>
public sealed class AllocationPlan
{
    private readonly decimal[] _caps;
    private readonly decimal[] _freeAllocation;
    private readonly Dictionary<int, decimal[]> _allocationByUnit;
    private readonly Dictionary<int, decimal[]> _bauByUnit;
    private readonly Dictionary<int, decimal[]> _offsetsByUnit;
    private readonly Dictionary<int, decimal> _growthByUnit;

    internal AllocationPlan(ISystemScope simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        Parameters parameters = simulation.Rules;
        Years = [.. Enumerable.Range(1, parameters.Years)];

        _caps = new decimal[parameters.Years];
        _freeAllocation = new decimal[parameters.Years];
        _allocationByUnit = [];
        _bauByUnit = [];
        _offsetsByUnit = [];
        _growthByUnit = [];

        Dictionary<string, SectorBausGrowth> growthBySector = parameters.BausGrowthBySector
            .ToDictionary(growth => growth.Sector, StringComparer.Ordinal);

        foreach (Unit unit in simulation.Units)
        {
            if (!growthBySector.TryGetValue(unit.Sector.Name, out SectorBausGrowth? growth))
            {
                throw new InvalidOperationException($"Sector '{unit.Sector.Name}' has no business-as-usual growth band.");
            }

            // Drawn in unit id order so the stream, and therefore the run, is reproducible.
            _growthByUnit[unit.Id] = simulation.Random.NextDecimal(growth.MinAnnualRate, growth.MaxAnnualRate);
        }

        LayOutYears(simulation, 1, parameters.Cap);

        foreach (int year in Years)
        {
            foreach (Unit unit in simulation.Units)
            {
                BausFor(unit, year)[year - 1] = Round(unit.BaselineEmissions * Pow(1m + _growthByUnit[unit.Id], year - 1));
                OffsetsFor(unit)[year - 1] = Round(BausFor(unit, year)[year - 1] * unit.OffsetSupplyShare);
            }
        }
    }

    /// <summary>
    /// The cap of a year on the run's path, counted from <paramref name="fromCap"/> in
    /// <paramref name="fromYear"/>: geometric by default, a straight line when the run asks for one.
    /// </summary>
    internal static decimal CapOnPath(Parameters rules, decimal fromCap, int fromYear, int year)
    {
        ArgumentNullException.ThrowIfNull(rules);

        int steps = year - fromYear;

        return rules.LinearCapReduction
            ? Round(fromCap * Math.Max(0m, 1m - (rules.AnnualCapReductionRate * steps)))
            : Round(fromCap * Pow(1m - rules.AnnualCapReductionRate, steps));
    }

    /// <summary>
    /// The free cake of a year with the given cap, under the run's rules as they stand: one share for
    /// every sector, or each sector's own share of its own slice.
    /// </summary>
    internal static decimal FreeCakeFor(ISystemScope simulation, Parameters rules, int year, decimal cap)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(rules);

        Sector[] sectors = [.. simulation.Sectors];
        decimal shareTotal = sectors.Sum(sector => sector.EmissionShare);

        decimal benchmarkTotal = simulation.Units.Sum(BenchmarkFor);
        Sector[] rest = [.. sectors.Where(sector => sector.IntensityBenchmark is null)];

        if (rest.Length == 0)
        {
            return benchmarkTotal;
        }

        decimal restTotal = rest.Sum(sector => sector.EmissionShare);
        decimal cake = rest.Any(sector => sector.FreeAllocationShare is not null)
            ? SectorCakes(cap, rest, restTotal, rules.FreeAllocationShareFor(year)).Sum()
            : Round(cap * rules.FreeAllocationShareFor(year));

        // A benchmark sector's free allocation is its benchmark times its units' output, taken
        // outside the share-based cake; the sectors left in the cake share what is left of it.
        return cake + benchmarkTotal;
    }

    /// <summary>
    /// Works out the cap, the free cake and every unit's share of it for <paramref name="fromYear"/> and
    /// every year after, from the rules as they now stand. The plan is built this way, and a trainer's
    /// change to the years not yet granted lays them out again the same way; earlier years are left alone.
    /// </summary>
    internal void LayOutYears(ISystemScope simulation, int fromYear, decimal fromCap)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        Parameters parameters = simulation.Rules;
        Sector[] yearSectors = [.. simulation.Sectors];

        for (int year = fromYear; year <= parameters.Years; year++)
        {
            _caps[year - 1] = CapOnPath(parameters, fromCap, fromYear, year);
            _freeAllocation[year - 1] = FreeCakeFor(simulation, parameters, year, _caps[year - 1]);

            decimal[] sectorCakes = CakesForLayout(simulation, parameters, year, _caps[year - 1], yearSectors);

            for (int index = 0; index < yearSectors.Length; index++)
            {
                Sector sector = yearSectors[index];
                Unit[] units = [.. simulation.Units.Where(unit => ReferenceEquals(unit.Sector, sector))];
                decimal[] unitCakes;

                if (sector.IntensityBenchmark is not null)
                {
                    unitCakes = [.. units.Select(BenchmarkFor)];
                }
                else
                {
                    // A unit's share of its sector's cake is weighted by its baseline and its
                    // allocation factor, so units on a generous historic basis come out long and the
                    // rest short while the sector's total is what it always was.
                    decimal sectorWeight = units.Sum(unit => unit.BaselineEmissions * unit.AllocationFactor);
                    unitCakes = units.Length > 0 && sectorWeight > 0m
                        ? Split(sectorCakes[index], [.. units.Select(unit => unit.BaselineEmissions * unit.AllocationFactor / sectorWeight)])
                        : new decimal[units.Length];
                }

                for (int unitIndex = 0; unitIndex < units.Length; unitIndex++)
                {
                    AllocationFor(units[unitIndex], year)[year - 1] = unitCakes[unitIndex];
                }
            }
        }
    }

    /// <summary>
    /// A new growth rate for a unit from <paramref name="fromYear"/> on: each later year's
    /// business-as-usual emissions are re-grown at the new rate rather than the old one, so a shock
    /// already set on a later year stays in the path. The year before is the one the new rate grows from.
    /// </summary>
    internal void ChangeGrowth(Unit unit, int fromYear, decimal rate)
    {
        ArgumentNullException.ThrowIfNull(unit);

        decimal old = BausGrowthFor(unit);
        decimal[] bau = BausFor(unit, fromYear);
        int anchor = Math.Max(fromYear - 1, 1);

        for (int year = Math.Max(fromYear, 2); year <= Years.Count; year++)
        {
            bau[year - 1] = Round(bau[year - 1] * Pow((1m + rate) / (1m + old), year - anchor));
        }

        _growthByUnit[unit.Id] = rate;
    }

    /// <summary>Multiplies every unit's offset supply from <paramref name="fromYear"/> on by <paramref name="factor"/>.</summary>
    internal void ScaleOffsetSupply(int fromYear, decimal factor)
    {
        foreach (decimal[] offsets in _offsetsByUnit.Values)
        {
            for (int year = fromYear; year <= Years.Count; year++)
            {
                offsets[year - 1] = Round(offsets[year - 1] * factor);
            }
        }
    }

    /// <summary>Each sector's free cake when shares are set per sector: its slice of the cap times its share.</summary>
    private static decimal[] SectorCakes(decimal cap, Sector[] sectors, decimal shareTotal, decimal systemShare) =>
        shareTotal > 0m
            ? [.. sectors.Select(sector => Round(cap * sector.EmissionShare / shareTotal * (sector.FreeAllocationShare ?? systemShare)))]
            : new decimal[sectors.Length];

    /// <summary>
    /// A unit's benchmark entitlement: its sector's benchmark times its annual output, in whole
    /// tonnes. A benchmark with no output to multiply is a scenario mistake, refused here so a
    /// run can never be built on it.
    /// </summary>
    private static decimal BenchmarkFor(Unit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);

        if (unit.Sector.IntensityBenchmark is not { } benchmark)
        {
            return 0m;
        }

        if (unit.AnnualOutput is not { } output)
        {
            throw new InvalidOperationException(
                $"Sector '{unit.Sector.Name}' sets an intensity benchmark, so unit '{unit.Name}' needs an AnnualOutput to multiply it by.");
        }

        return Round(benchmark * output);
    }

    /// <summary>
    /// Each sector's cake for laying out, aligned with <paramref name=\"sectors\"/>: benchmark
    /// sectors take nothing from the share-based cake (their units are entitled by benchmark),
    /// and the sectors left in the cake share the share-based part of <see cref=\"FreeCakeFor\"/>.
    /// </summary>
    private static decimal[] CakesForLayout(ISystemScope simulation, Parameters rules, int year, decimal cap, Sector[] sectors)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(sectors);

        decimal[] cakes = new decimal[sectors.Length];
        List<(int Index, Sector Sector)> rest = [.. sectors.Select((sector, index) => (index, sector)).Where(entry => entry.sector.IntensityBenchmark is null)];

        if (rest.Count == 0)
        {
            return cakes;
        }

        if (rest.Any(entry => entry.Sector.FreeAllocationShare is not null))
        {
            decimal restTotal = rest.Sum(entry => entry.Sector.EmissionShare);
            decimal[] slices = SectorCakes(cap, [.. rest.Select(entry => entry.Sector)], restTotal, rules.FreeAllocationShareFor(year));

            for (int position = 0; position < rest.Count; position++)
            {
                cakes[rest[position].Index] = slices[position];
            }
        }
        else
        {
            decimal restTotal = rest.Sum(entry => entry.Sector.EmissionShare);
            decimal cake = Round(cap * rules.FreeAllocationShareFor(year));
            decimal[] split = restTotal > 0m
                ? Split(cake, [.. rest.Select(entry => entry.Sector.EmissionShare / restTotal)])
                : new decimal[rest.Count];

            for (int position = 0; position < rest.Count; position++)
            {
                cakes[rest[position].Index] = split[position];
            }
        }

        return cakes;
    }

    /// <summary>The virtual years the plan covers, in order.</summary>
    public IReadOnlyList<int> Years { get; }

    /// <summary>The trading system's cap for a year, in tonnes CO2e.</summary>
    public decimal CapForYear(int year) => _caps[YearIndex(year)];

    /// <summary>The part of the cap handed out free across all sectors in a year.</summary>
    public decimal FreeAllocationForYear(int year) => _freeAllocation[YearIndex(year)];

    /// <summary>The part of the cap the government keeps to auction, in a year.</summary>
    public decimal AuctionableVolumeForYear(int year) => CapForYear(year) - FreeAllocationForYear(year);

    /// <summary>A unit's free allocation for a year; fixed up front and identical every year in share.</summary>
    public decimal FreeAllocationFor(Unit unit, int year)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return AllocationFor(unit, year)[YearIndex(year)];
    }

    public decimal FreeAllocationFor(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);

        YearIndex(year);

        return company.Units.Sum(unit => FreeAllocationFor(unit, year));
    }

    /// <summary>The offsets a unit is handed in a year with its free allocation.</summary>
    public decimal OffsetSupplyFor(Unit unit, int year)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return OffsetsFor(unit)[YearIndex(year)];
    }

    public decimal OffsetSupplyFor(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);
        YearIndex(year);

        return company.Units.Sum(unit => OffsetSupplyFor(unit, year));
    }

    /// <summary>The offsets the whole system hands out with a year's allocation.</summary>
    public decimal OffsetSupplyForYear(int year)
    {
        int index = YearIndex(year);

        return _offsetsByUnit.Values.Sum(offsets => offsets[index]);
    }

    /// <summary>The unit's business-as-usual emissions in a year, grown from its baseline.</summary>
    public decimal BausEmissionsFor(Unit unit, int year)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return BausFor(unit, year)[YearIndex(year)];
    }

    public decimal BausEmissionsFor(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);

        YearIndex(year);

        return company.Units.Sum(unit => BausEmissionsFor(unit, year));
    }

    /// <summary>The annual growth rate drawn for a unit from its sector's band.</summary>
    public decimal BausGrowthFor(Unit unit)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return _growthByUnit.TryGetValue(unit.Id, out decimal growth)
            ? growth
            : throw new KeyNotFoundException($"Unit {unit.Id} is not part of this allocation plan.");
    }

    /// <summary>
    /// Applies an administrator's end-of-year modification to one unit-year: a physical shock
    /// that adds tonnes to the unit's business-as-usual emissions, or removes them when the
    /// change is negative. The figure is written into the unit's business-as-usual path rather
    /// than kept beside it, so it survives a save and reload with the rest of the plan and every
    /// later reading - the forecast position, the abatement cap and the year-end obligation - sees
    /// the modified number. A unit can never be pushed below zero emissions.
    /// </summary>
    /// <returns>The unit's business-as-usual emissions for that year after the change.</returns>
    public decimal ApplyEmissionShock(Unit unit, int year, decimal deltaTonnes)
    {
        ArgumentNullException.ThrowIfNull(unit);

        if (!_growthByUnit.ContainsKey(unit.Id))
        {
            throw new KeyNotFoundException($"Unit {unit.Id} is not part of this allocation plan.");
        }

        if (deltaTonnes == 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaTonnes),
                deltaTonnes,
                "An end-of-year modification must change the unit's emissions.");
        }

        decimal[] bau = BausFor(unit, year);
        int index = YearIndex(year);
        decimal updated = bau[index] + deltaTonnes;
        bau[index] = updated < 0m ? 0m : updated;

        return bau[index];
    }

    /// <summary>
    /// Lands each unit's emissions for a year somewhere within its range of the forecast (its sector's,
    /// or else <paramref name="range"/>),
    /// either way, drawn in unit id order from the run's stream so a replay draws the same. Like a shock
    /// it is written into the business-as-usual path, so a save keeps it and every later reading sees
    /// it. A range of zero draws nothing, which keeps every later draw where it always was.
    /// </summary>
    internal void ApplyEmissionVariation(int year, IReadOnlyList<Unit> units, decimal range, SimulationRandom random)
    {
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(random);

        int index = YearIndex(year);

        // A sector with a range of its own varies by it; the rest take the system's range.
        foreach (Unit unit in units.OrderBy(unit => unit.Id))
        {
            decimal unitRange = unit.Sector.EmissionVariationRange ?? range;

            if (unitRange > 0m && _bauByUnit.TryGetValue(unit.Id, out decimal[]? bau))
            {
                bau[index] = Round(bau[index] * (1m + random.NextDecimal(-unitRange, unitRange)));
            }
        }
    }

    /// <summary>
    /// Puts back the plan a snapshot was taken with, instead of recomputing it. The growth draw
    /// is restored rather than repeated: it came out of the simulation's random stream, so
    /// re-drawing it would both change this plan's business-as-usual path and shift every later
    /// draw in the run.
    /// </summary>
    internal void Restore(AllocationPlanSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        if (snapshot.Caps.Count != _caps.Length || snapshot.FreeAllocation.Count != _freeAllocation.Length)
        {
            throw new ArgumentException(
                $"The plan covers {_caps.Length} years but the snapshot covers {snapshot.Caps.Count}.",
                nameof(snapshot));
        }

        for (int index = 0; index < snapshot.Caps.Count; index++)
        {
            _caps[index] = snapshot.Caps[index];
            _freeAllocation[index] = snapshot.FreeAllocation[index];
        }

        _allocationByUnit.Clear();
        _bauByUnit.Clear();
        _offsetsByUnit.Clear();
        _growthByUnit.Clear();

        foreach (UnitAllocationSnapshot unit in snapshot.Units)
        {
            if (unit.FreeAllocation.Count != _caps.Length || unit.BausEmissions.Count != _caps.Length)
            {
                throw new ArgumentException(
                    $"Unit {unit.UnitId} has {unit.FreeAllocation.Count} years in the snapshot but the plan covers {_caps.Length}.",
                    nameof(snapshot));
            }

            _growthByUnit[unit.UnitId] = unit.BausGrowth;
            _allocationByUnit[unit.UnitId] = [.. unit.FreeAllocation];
            _bauByUnit[unit.UnitId] = [.. unit.BausEmissions];
            // A save from before the scenario carried an offset supply had none.
            _offsetsByUnit[unit.UnitId] = unit.OffsetSupply is { Count: > 0 } offsets ? [.. offsets] : new decimal[_caps.Length];
        }
    }

    private decimal[] AllocationFor(Unit unit, int year)
    {
        _ = year;

        if (!_allocationByUnit.TryGetValue(unit.Id, out decimal[]? allocation))
        {
            allocation = new decimal[Years.Count];
            _allocationByUnit[unit.Id] = allocation;
        }

        return allocation;
    }

    private decimal[] BausFor(Unit unit, int year)
    {
        _ = year;

        if (!_bauByUnit.TryGetValue(unit.Id, out decimal[]? bau))
        {
            bau = new decimal[Years.Count];
            _bauByUnit[unit.Id] = bau;
        }

        return bau;
    }

    private decimal[] OffsetsFor(Unit unit)
    {
        if (!_offsetsByUnit.TryGetValue(unit.Id, out decimal[]? offsets))
        {
            offsets = new decimal[Years.Count];
            _offsetsByUnit[unit.Id] = offsets;
        }

        return offsets;
    }

    private int YearIndex(int year)
    {
        return year >= 1 && year <= Years.Count
            ? year - 1
            : throw new ArgumentOutOfRangeException(nameof(year), year, $"This simulation runs for {Years.Count} years.");
    }

    /// <summary>
    /// Splits <paramref name="total"/> by <paramref name="shares"/> so the parts add up to the
    /// total exactly: each part gets its floor, and the leftover tonnes go to the largest
    /// remainders, ties first by position.
    /// </summary>
    private static decimal[] Split(decimal total, IReadOnlyList<decimal> shares)
    {
        decimal[] parts = new decimal[shares.Count];
        decimal[] remainders = new decimal[shares.Count];
        decimal assigned = 0m;

        for (int index = 0; index < shares.Count; index++)
        {
            decimal exact = total * shares[index];
            parts[index] = decimal.Floor(exact);
            remainders[index] = exact - parts[index];
            assigned += parts[index];
        }

        int leftover = (int)(total - assigned);
        int[] order = [.. Enumerable.Range(0, shares.Count)
            .OrderByDescending(index => remainders[index])
            .ThenBy(index => index)];

        for (int index = 0; index < leftover; index++)
        {
            parts[order[index]] += 1m;
        }

        return parts;
    }

    private static decimal Pow(decimal value, int exponent)
    {
        decimal result = 1m;

        for (int power = 0; power < exponent; power++)
        {
            result *= value;
        }

        return result;
    }

    private static decimal Round(decimal value) => Math.Round(value, 0, MidpointRounding.AwayFromZero);
}
