using CarbonSim.Engine.Bots;

namespace CarbonSim.Engine.Domain;

/// <summary>A sector of the economy whose units are covered by a trading system.</summary>
public sealed class Sector
{
    private readonly List<AbatementMenu> _abatementMenu;

    public Sector(
        string name,
        decimal emissionShare,
        IReadOnlyList<AbatementMenu>? abatementMenu = null,
        decimal? freeAllocationShare = null,
        decimal? emissionVariationRange = null,
        decimal? carbonIntensityTarget = null,
        decimal carbonIntensityGrowth = 0m,
        decimal? aiShare = null,
        BotDifficulty? aiDifficulty = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A sector needs a name.", nameof(name));
        }

        if (emissionShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(emissionShare),
                emissionShare,
                "A sector emission share is a fraction of the cap, so it must be between 0 and 1.");
        }

        if (freeAllocationShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(freeAllocationShare),
                freeAllocationShare,
                "A sector's free allocation share is a fraction of its slice of the cap, so it must be between 0 and 1.");
        }

        if (emissionVariationRange is < 0m or >= 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(emissionVariationRange),
                emissionVariationRange,
                "A sector's emission variation range is a share of its forecast, at least 0 and below 1.");
        }

        if (carbonIntensityTarget is < 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(carbonIntensityTarget),
                carbonIntensityTarget,
                "A sector's carbon intensity target is tonnes per unit of normal operating profit, so it cannot be negative.");
        }

        if (carbonIntensityGrowth <= -1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(carbonIntensityGrowth),
                carbonIntensityGrowth,
                "A sector's carbon intensity target cannot fall by 100% or more in a year.");
        }

        if (aiShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiShare),
                aiShare,
                "The share of a sector's companies the bots run must be between 0 and 1.");
        }

        Name = name.Trim();
        EmissionShare = emissionShare;
        _abatementMenu = [.. abatementMenu ?? []];
        FreeAllocationShare = freeAllocationShare;
        EmissionVariationRange = emissionVariationRange;
        CarbonIntensityTarget = carbonIntensityTarget;
        CarbonIntensityGrowth = carbonIntensityGrowth;
        AiShare = aiShare;
        AiDifficulty = aiDifficulty;
    }

    public string Name { get; }

    /// <summary>Share of the trading system's cap this sector's units emit.</summary>
    public decimal EmissionShare { get; }

    /// <summary>
    /// The abatement projects every unit of this sector may buy, sized per unit through
    /// <see cref="AbatementMenu.For"/>.
    /// </summary>
    public IReadOnlyList<AbatementMenu> AbatementMenu => _abatementMenu;

    /// <summary>
    /// The share of this sector's slice of the cap handed out free, where the exercise sets one per
    /// sector (catalog `FreeAllocationSectorAllocation`); null takes the trading system's share.
    /// </summary>
    public decimal? FreeAllocationShare { get; }

    /// <summary>
    /// How far this sector's units may land from their forecast each year (catalog
    /// `EmissionVariationRange` on the sector); null takes the trading system's range.
    /// </summary>
    public decimal? EmissionVariationRange { get; }

    /// <summary>
    /// The sector's benchmark in year 1, in tonnes CO2e per unit of normal operating profit (catalog
    /// `CarbonIntensityTarget`). Set, it replaces the sector's share of the cap: each of its units is
    /// allocated the benchmark times what it earns in a normal year, whatever its allocation factor, and
    /// the cap no longer bounds what the sector is given. Null allocates by share, as before.
    /// Assumption: the clone has no physical output, so normal operating profit is the output the
    /// benchmark is measured against, which is how the catalog's own label words it.
    /// </summary>
    public decimal? CarbonIntensityTarget { get; }

    /// <summary>
    /// How the benchmark moves each year after the first, as a share (catalog `CarbonIntensityGrowth`);
    /// negative tightens it. Ignored without a <see cref="CarbonIntensityTarget"/>.
    /// </summary>
    public decimal CarbonIntensityGrowth { get; }

    /// <summary>
    /// The share of this sector's companies the bots run (catalog `AIDistributionWithinSector`).
    /// Assumption: the scenario loader hands the last companies of the sector, in file order, to the
    /// bots and the rest to people, rounding to the nearest company; null keeps the owner each company
    /// names. Kept here once the owners are set, so the exercise can say what it asked for.
    /// </summary>
    public decimal? AiShare { get; }

    /// <summary>
    /// How many of a sector's <paramref name="companies"/> an AI share hands to the bots: the nearest
    /// whole company, half away from zero. The loader and the setup screen both count this way.
    /// </summary>
    public static int AiCompanyCount(decimal share, int companies) =>
        (int)Math.Round(companies * share, MidpointRounding.AwayFromZero);

    /// <summary>
    /// How sharp this sector's bots are, where it differs from the exercise's
    /// <see cref="Parameters.AiDifficulty"/>; null plays at the exercise's difficulty.
    /// </summary>
    public BotDifficulty? AiDifficulty { get; }

    /// <summary>The benchmark for a year, or null when the sector is allocated by share.</summary>
    public decimal? CarbonIntensityTargetFor(int year) =>
        CarbonIntensityTarget is { } target ? target * Pow(1m + CarbonIntensityGrowth, year - 1) : null;

    /// <summary>Puts a project on the menu: in place of the one with its code, or at the end.</summary>
    internal void SetAbatementMenu(AbatementMenu entry)
    {
        int index = _abatementMenu.FindIndex(existing => existing.Code == entry.Code);

        if (index < 0)
        {
            _abatementMenu.Add(entry);
        }
        else
        {
            _abatementMenu[index] = entry;
        }
    }

    public override string ToString() => Name;

    private static decimal Pow(decimal value, int exponent)
    {
        decimal result = 1m;

        for (int power = 0; power < exponent; power++)
        {
            result *= value;
        }

        return result;
    }
}
