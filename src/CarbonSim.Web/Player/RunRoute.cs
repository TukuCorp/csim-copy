namespace CarbonSim.Web.Player;

/// <summary>
/// Reads the run a page belongs to out of its address, <c>/run/{id}/screen</c>. The layout needs
/// the same answer the page's route parameter carries, and a layout cannot take a route parameter,
/// so the address is the one place both agree on.
/// </summary>
public static class RunRoute
{
    public const string Prefix = "run";

    public static Guid? SimulationId(string? uri)
    {
        string[] parts = Segments(uri);

        return parts.Length >= 2
            && string.Equals(parts[0], Prefix, StringComparison.OrdinalIgnoreCase)
            && Guid.TryParse(parts[1], out Guid simulationId)
                ? simulationId
                : null;
    }

    /// <summary>The parts of an address's path; none when it is not an address.</summary>
    internal static string[] Segments(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.RelativeOrAbsolute, out Uri? parsed))
        {
            return [];
        }

        string path = parsed.IsAbsoluteUri ? parsed.AbsolutePath : uri;

        return path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
    }

    public static string Screen(Guid simulationId, string screen) => $"/{Prefix}/{simulationId:D}/{screen}";
}
