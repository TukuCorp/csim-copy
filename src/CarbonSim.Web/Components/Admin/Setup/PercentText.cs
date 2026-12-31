using System.Globalization;

namespace CarbonSim.Web.Components.Admin.Setup;

/// <summary>Shares as the setup screen writes and reads them: a fraction behind, a percentage on screen.</summary>
internal static class PercentText
{
    /// <summary>
    /// A share written the way the rest of the console writes it: three hundredths reads as "3%" and
    /// the fraction stays behind it. An unsaved field keeps whatever it held.
    /// </summary>
    public static string Text(decimal? share) =>
        share is null ? string.Empty : (share.Value * 100m).ToString("0.###", CultureInfo.CurrentCulture) + "%";

    /// <summary>
    /// Reads a percentage back into a fraction. The trainer may type the number the console showed
    /// them - "3" or "3%" both mean three hundredths - so a bare number is a percentage, not a share.
    /// </summary>
    public static void Read(string? text, Action<decimal?> set)
    {
        ArgumentNullException.ThrowIfNull(set);

        string typed = (text ?? string.Empty).Trim().TrimEnd('%').Trim();

        if (decimal.TryParse(typed, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal percent))
        {
            set(percent / 100m);
        }
    }

    /// <summary>As <see cref="Read"/>, but an empty box clears the value, for a setting that may be left unset.</summary>
    public static void ReadOptional(string? text, Action<decimal?> set)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            set(null);
            return;
        }

        Read(text, set);
    }

    /// <summary>A list of shares written as the percentages a trainer types, "90; 85; 80".</summary>
    public static string ListText(IReadOnlyList<decimal>? shares) =>
        shares is null ? string.Empty : string.Join("; ", shares.Select(share => (share * 100m).ToString("0.###", CultureInfo.CurrentCulture)));

    /// <summary>
    /// Reads a list of percentages back into shares. The separator is a semicolon, so a decimal comma
    /// reads as one number; an empty box, or one that does not read, leaves the setting unset.
    /// </summary>
    public static List<decimal>? ReadList(string? text)
    {
        List<decimal> shares = [];

        foreach (string part in (text ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!decimal.TryParse(part.TrimEnd('%').Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out decimal percent))
            {
                return null;
            }

            shares.Add(percent / 100m);
        }

        return shares.Count > 0 ? shares : null;
    }
}
