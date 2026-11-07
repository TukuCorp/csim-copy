namespace CarbonSim.Engine.Domain;

/// <summary>
/// An emitting facility. Emissions are not tracked here yet: this is the identity,
/// ownership and baseline shape that allocation, abatement and trading build on.
/// </summary>
public sealed class Unit
{
    private readonly List<AbatementOption> _abatementOptions;

    public Unit(
        int id,
        string name,
        Company company,
        decimal baselineEmissions,
        IReadOnlyList<AbatementOption>? abatementOptions = null,
        decimal normalOperatingProfit = 0m,
        decimal allocationFactor = 1m,
        decimal offsetSupplyShare = 0m,
        decimal maximumAbatementShare = 1m,
        bool allowReimplement = false,
        decimal? annualOutput = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A unit needs a name.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(company);

        if (baselineEmissions < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(baselineEmissions),
                baselineEmissions,
                "Baseline emissions cannot be negative.");
        }

        if (allocationFactor <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(allocationFactor),
                allocationFactor,
                "A unit's allocation factor has to be greater than zero.");
        }

        if (offsetSupplyShare < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offsetSupplyShare),
                offsetSupplyShare,
                "A unit's offset supply cannot be negative.");
        }

        if (maximumAbatementShare is <= 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumAbatementShare),
                maximumAbatementShare,
                "The most a unit may abate is a share of its emissions, above 0 and at most 1.");
        }

        if (annualOutput is <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(annualOutput),
                annualOutput,
                "A unit's annual output is a physical quantity, so it must be greater than zero.");
        }

        Id = id;
        Name = name.Trim();
        Company = company;
        BaselineEmissions = baselineEmissions;
        _abatementOptions = [.. abatementOptions ?? []];
        NormalOperatingProfit = normalOperatingProfit;
        AllocationFactor = allocationFactor;
        OffsetSupplyShare = offsetSupplyShare;
        MaximumAbatementShare = maximumAbatementShare;
        AllowReimplement = allowReimplement;
        AnnualOutput = annualOutput;
    }

    public int Id { get; }

    public string Name { get; }

    public Company Company { get; }

    /// <summary>The sector the unit is covered under, taken from its company.</summary>
    public Sector Sector => Company.Sector;

    /// <summary>The trading system the unit complies in, taken from its company.</summary>
    public TradingSystem System => Company.System;

    /// <summary>Year-0 emissions in tonnes CO2e, before business-as-usual growth.</summary>
    public decimal BaselineEmissions { get; }

    /// <summary>
    /// What the unit produces in a year, in the physical units the sector's intensity benchmark
    /// is quoted in. Only read where a benchmark is set; null elsewhere. The clone holds it
    /// constant across years: it sizes free allocation, not the emissions path.
    /// </summary>
    public decimal? AnnualOutput { get; }

    /// <summary>
    /// How this unit's baseline is weighted when its sector's free cake is shared out. One is a
    /// plain baseline share; a unit above one was allocated on a more generous historic basis than
    /// its baseline implies, which is what leaves it holding more allowances than it needs, and a
    /// unit below one was allocated on a tighter basis. Scenario data, and the only thing in the
    /// clone that produces a two-sided market: with every unit on the same basis the whole fleet
    /// is short by the same fraction and nobody has anything to sell.
    /// </summary>
    public decimal AllocationFactor { get; }

    /// <summary>
    /// The share of its business-as-usual emissions the unit is handed in offsets each year, with
    /// its free allocation: the scenario's offset supply. A unit above the offset usage limit is an
    /// offset provider, holding more than it may surrender and selling the rest.
    /// </summary>
    public decimal OffsetSupplyShare { get; }

    /// <summary>
    /// Abatement projects this unit may implement, cheapest first is not guaranteed. An implemented
    /// project is known by its position here, so a project only ever replaces one at the same position.
    /// </summary>
    public IReadOnlyList<AbatementOption> AbatementOptions => _abatementOptions;

    /// <summary>
    /// The most of its emissions the unit's abatement may remove in a year, as a share (catalog
    /// `MaximumQuantityOfAbatement`); one is everything it emits, the limit that always applied.
    /// Assumption: the catalog gives only a name and "(%)", so it is read as a share of the unit's
    /// emissions in a year rather than a count of projects.
    /// </summary>
    public decimal MaximumAbatementShare { get; }

    /// <summary>
    /// Whether a project that has run its life may be bought again (catalog `AllowReimplement`);
    /// off, a project is bought once.
    /// </summary>
    public bool AllowReimplement { get; }

    /// <summary>
    /// Whether a bot trades this unit for its owner. Human players switch it on per unit to get
    /// the original's trade assistance; AI companies are automated whether this is set or not.
    /// </summary>
    public bool AutoTrade { get; set; }

    /// <summary>
    /// What the unit earns in a normal year before abatement and compliance, in simulation
    /// currency. Scenario data: the clone does not model the unit's physical output.
    /// </summary>
    public decimal NormalOperatingProfit { get; }

    /// <summary>Puts a project on the menu: in place of the one with its code, or at the end.</summary>
    internal void SetAbatementOption(AbatementOption option)
    {
        int index = _abatementOptions.FindIndex(existing => existing.Code == option.Code);

        if (index < 0)
        {
            _abatementOptions.Add(option);
        }
        else
        {
            _abatementOptions[index] = option;
        }
    }

    public override string ToString() => Name;
}
