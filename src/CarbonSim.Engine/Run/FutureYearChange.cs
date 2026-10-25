using CarbonSim.Engine.Domain;

namespace CarbonSim.Engine.Run;

/// <summary>
/// The trainer's end-of-year modifications for the years not yet granted (catalog
/// `EndOfYearModifications`). A null, or an empty growth list, leaves that part of the plan as it is.
/// </summary>
public sealed record FutureYearChange
{
    /// <summary>The cap for the first year not yet granted; later years follow the reduction rate from it.</summary>
    public decimal? Cap { get; init; }

    /// <summary>The share the cap falls by each year from the first year not yet granted.</summary>
    public decimal? AnnualCapReductionRate { get; init; }

    /// <summary>The system's free share for every year not yet granted.</summary>
    public decimal? FreeAllocationShare { get; init; }

    /// <summary>A new business-as-usual growth band for each sector named.</summary>
    public IReadOnlyList<SectorBausGrowth> Growth { get; init; } = [];

    /// <summary>What the offsets handed out in the years not yet granted are multiplied by (1 = unchanged).</summary>
    public decimal? OffsetSupplyFactor { get; init; }
}
