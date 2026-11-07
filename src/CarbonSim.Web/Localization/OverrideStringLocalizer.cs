using System.Globalization;
using CarbonSim.Web.Resources;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Localization;

/// <summary>
/// The shared localiser with the trainer's host overrides laid over it. Whatever the trainer
/// saves on the translations page is what every screen reads from the next render, with no
/// restart: the service re-reads its file whenever it changes.
/// </summary>
public sealed class OverrideStringLocalizer : IStringLocalizer<SharedStrings>
{
    private readonly IStringLocalizer<SharedStrings> _inner;
    private readonly TranslationOverrideService _overrides;

    public OverrideStringLocalizer(IStringLocalizer<SharedStrings> inner, TranslationOverrideService overrides)
    {
        _inner = inner;
        _overrides = overrides;
    }

    public LocalizedString this[string name] => Translate(name, null);

    public LocalizedString this[string name, params object[] arguments] => Translate(name, arguments);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures)
    {
        string culture = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

        foreach (LocalizedString inner in _inner.GetAllStrings(includeParentCultures))
        {
            string? saved = _overrides.Get(inner.Name, culture);

            yield return saved is null
                ? inner
                : new LocalizedString(inner.Name, saved, resourceNotFound: false, searchedLocation: _overrides.FilePath);
        }
    }

    private LocalizedString Translate(string name, object[]? arguments)
    {
        ArgumentNullException.ThrowIfNull(name);

        string? saved = _overrides.Get(name, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

        if (saved is null)
        {
            return arguments is null ? _inner[name] : _inner[name, arguments];
        }

        if (arguments is { Length: > 0 })
        {
            try
            {
                saved = string.Format(CultureInfo.CurrentCulture, saved, arguments);
            }
            catch (FormatException)
            {
                // A mistyped override reads as written rather than taking its screen down.
            }
        }

        return new LocalizedString(name, saved, resourceNotFound: false, searchedLocation: _overrides.FilePath);
    }
}
