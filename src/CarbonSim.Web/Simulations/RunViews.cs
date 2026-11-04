using CarbonSim.Engine.Domain;
using CarbonSim.Web.Player;

namespace CarbonSim.Web.Simulations;

/// <summary>
/// The small pieces of a run's state that the player's screens and the console read the same way,
/// built in one place so the two cannot drift apart.
/// </summary>
internal static class RunViews
{
    /// <summary>
    /// The year a run is about. Nothing has begun while a run is pending, so the year it is
    /// waiting to play is year one rather than a year zero no screen has anything to say about.
    /// </summary>
    public static int YearOf(Simulation simulation) => Math.Max(1, simulation.CurrentYear);

    /// <summary>A sector's intensity benchmark for the year and its AI distribution, as both screens show them.</summary>
    public static SectorSettingsView SectorSettings(Simulation simulation, Sector sector, int year)
    {
        Company[] companies = [.. simulation.Companies.Where(company => ReferenceEquals(company.Sector, sector))];

        return new SectorSettingsView(
            sector.CarbonIntensityTargetFor(year),
            sector.CarbonIntensityGrowth,
            sector.AiShare,
            companies.Count(company => company.Owner.Kind == PlayerKind.Ai),
            companies.Length,
            sector.AiDifficulty?.ToString());
    }

    /// <summary>The government's allowance reserve, one row per vintage it was issued for.</summary>
    public static List<HoldingView> Reserve(Simulation simulation) =>
    [
        .. simulation.Allocation.Years.Select(vintage => new HoldingView(
            ProductView.Allowance(vintage),
            simulation.Government.Held(vintage),
            simulation.Government.Issued(vintage))),
    ];
}

