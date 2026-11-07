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
        decimal? intensityBenchmark = null,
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

        if (intensityBenchmark is <= 0m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(intensityBenchmark),
                intensityBenchmark,
                "An intensity benchmark is tonnes of CO2e per unit of output, so it must be greater than zero.");
        }

        if (aiShare is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(
                nameof(aiShare),
                aiShare,
                "The AI share is the fraction of the sector's companies run by bots, so it must be between 0 and 1.");
        }

        Name = name.Trim();
        EmissionShare = emissionShare;
        _abatementMenu = [.. abatementMenu ?? []];
        FreeAllocationShare = freeAllocationShare;
        EmissionVariationRange = emissionVariationRange;
        IntensityBenchmark = intensityBenchmark;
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
    /// The intensity target for this sector in tCO2e per unit of output (catalog
    /// `CarbonIntensityTarget`); null, the default, allocates by emission share as before.
    /// Assumption: the original names a target but no arithmetic, so a benchmark sector's free
    /// allocation is the benchmark times each unit's annual output.
    /// </summary>
    public decimal? IntensityBenchmark { get; }

    /// <summary>
    /// The share of this sector's companies run by bots (catalog `AIDistributionWithinSector`);
    /// null leaves the draft's owners as the administrator arranged them.
    /// </summary>
    public decimal? AiShare { get; }

    /// <summary>
    /// How sharp this sector's bots are; null plays at the exercise-wide difficulty.
    /// </summary>
    public BotDifficulty? AiDifficulty { get; }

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
}
