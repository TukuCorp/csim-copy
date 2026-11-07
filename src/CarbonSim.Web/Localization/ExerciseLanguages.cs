using System.Globalization;

namespace CarbonSim.Web.Localization;

/// <summary>
/// The languages one host speaks: English and Vietnamese, and whatever the trainer has added on the
/// translations page (admin #39). It is a host-level object rather than a static list so the
/// localization middleware can keep the very list an added language is appended to, and so a test
/// that adds a language cannot change what another host, or another test, sees.
/// </summary>
public sealed class ExerciseLanguages
{
    private readonly object _gate = new();
    private readonly List<string> _codes = [CarbonSimCultures.Default, CarbonSimCultures.Vietnamese];
    private readonly List<CultureInfo> _cultures =
    [
        new(CarbonSimCultures.Default),
        new(CarbonSimCultures.Vietnamese),
    ];

    /// <summary>Every language code this host offers, English first.</summary>
    public IReadOnlyList<string> Codes
    {
        get
        {
            lock (_gate)
            {
                return [.. _codes];
            }
        }
    }

    /// <summary>
    /// The same languages as cultures. The localization middleware keeps this list rather than a
    /// copy of it, so a language added on the console is accepted on the next request.
    /// </summary>
    public IList<CultureInfo> Cultures => _cultures;

    /// <summary>Adds a language every screen may then be switched to; a repeat is harmless.</summary>
    public void Add(string culture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);

        string normalized = culture.Trim().ToLowerInvariant();

        lock (_gate)
        {
            if (_codes.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            _codes.Add(normalized);
            _cultures.Add(new CultureInfo(normalized));
        }
    }

    /// <summary>Whether a code is one of this host's languages.</summary>
    public bool Contains(string culture) => Codes.Contains(culture, StringComparer.OrdinalIgnoreCase);
}
