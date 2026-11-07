using System.Globalization;
using System.Resources;
using System.Text.Json;
using CarbonSim.Web.Resources;

namespace CarbonSim.Web.Localization;

/// <summary>One resource key with the shipped values and the host's own overrides.</summary>
public sealed record TranslationEntry(
    string Key,
    string English,
    string Vietnamese,
    string? OverrideEnglish,
    string? OverrideVietnamese);

/// <summary>
/// The trainer's host-level translation overrides, kept in a JSON file in the app data folder
/// (<c>App_Data/translation-overrides.json</c> unless the host names its own file). The file is
/// re-read whenever it changes, so a saved override takes effect without a restart. Shape:
/// <c>{"en": {"Key": "value"}, "vi": {...}}</c>.
/// </summary>
public sealed class TranslationOverrideService
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static readonly ResourceManager Neutral = new(typeof(SharedStrings).FullName!, typeof(SharedStrings).Assembly);

    private readonly object _gate = new();
    private readonly string _path;
    private long _checkedLength = -1;
    private DateTime _checkedWrite = DateTime.MinValue;
    private Dictionary<string, Dictionary<string, string>> _overrides = new(StringComparer.OrdinalIgnoreCase);

    public TranslationOverrideService(IHostEnvironment environment, CarbonSimHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);

        _path = string.IsNullOrWhiteSpace(options.TranslationOverridesFile)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "translation-overrides.json")
            : options.TranslationOverridesFile;
    }

    /// <summary>Where the overrides live, so the console page and the tests can say so.</summary>
    public string FilePath => _path;

    /// <summary>The host's own value for a key and culture, or null to keep the shipped one.</summary>
    public string? Get(string key, string culture)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(culture);

        return CultureOverrides(Normalize(culture)).TryGetValue(key, out string? value) ? value : null;
    }

    /// <summary>Every resource key with the shipped values and whatever the host overrides.</summary>
    public IReadOnlyList<TranslationEntry> Entries()
    {
        Dictionary<string, string> english = CultureOverrides("en");
        Dictionary<string, string> vietnamese = CultureOverrides("vi");
        CultureInfo vi = new(CarbonSimCultures.Vietnamese);

        List<TranslationEntry> entries = [];

        foreach (string key in Keys())
        {
            entries.Add(new TranslationEntry(
                key,
                Neutral.GetString(key, CultureInfo.InvariantCulture) ?? string.Empty,
                Neutral.GetString(key, vi) ?? string.Empty,
                english.TryGetValue(key, out string? en) ? en : null,
                vietnamese.TryGetValue(key, out string? viValue) ? viValue : null));
        }

        return entries;
    }

    /// <summary>
    /// Saves the host's value for a key and culture. An empty value clears the override, so the
    /// shipped wording shows again.
    /// </summary>
    public Task SetAsync(string key, string culture, string? value, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(culture);

        string normalized = Normalize(culture);
        Validate(normalized, key);

        lock (_gate)
        {
            Dictionary<string, Dictionary<string, string>> current = LoadLocked();

            if (string.IsNullOrWhiteSpace(value))
            {
                if (current.TryGetValue(normalized, out Dictionary<string, string>? kept))
                {
                    kept.Remove(key);
                }
            }
            else
            {
                if (!current.TryGetValue(normalized, out Dictionary<string, string>? kept))
                {
                    kept = new Dictionary<string, string>(StringComparer.Ordinal);
                    current[normalized] = kept;
                }

                kept[key] = value.Trim();
            }

            SaveLocked(current);
        }

        return Task.CompletedTask;
    }

    /// <summary>Drops the host's value for a key and culture, restoring the shipped wording.</summary>
    public Task ClearAsync(string key, string culture, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(culture);

        return SetAsync(key, culture, null, cancellationToken);
    }

    private static string Normalize(string culture) => culture.ToLowerInvariant();

    private static void Validate(string culture, string key)
    {
        if (!CarbonSimCultures.Supported.Contains(culture, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The host speaks {string.Join(" and ", CarbonSimCultures.Supported)} (was '{culture}').", nameof(culture));
        }

        if (!Keys().Contains(key, StringComparer.Ordinal))
        {
            throw new ArgumentException($"'{key}' is not a shipped resource key, so there is nothing to override.", nameof(key));
        }
    }

    /// <summary>Every key the neutral resources carry, in one order for the console page.</summary>
    private static IReadOnlyList<string> Keys()
    {
        ResourceSet? set = Neutral.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)
            ?? Neutral.GetResourceSet(new CultureInfo(CarbonSimCultures.Default), createIfNotExists: true, tryParents: true);

        return set is null
            ? throw new InvalidOperationException("The shipped string resources could not be read.")
            : [.. set.Cast<System.Collections.DictionaryEntry>().Select(entry => (string)entry.Key).OrderBy(key => key, StringComparer.Ordinal)];
    }

    private Dictionary<string, string> CultureOverrides(string culture)
    {
        lock (_gate)
        {
            RefreshLocked();
            return _overrides.TryGetValue(culture, out Dictionary<string, string>? kept)
                ? new Dictionary<string, string>(kept, StringComparer.Ordinal)
                : new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private void RefreshLocked()
    {
        long length = -1;
        DateTime written = DateTime.MinValue;

        if (File.Exists(_path))
        {
            FileInfo info = new(_path);
            length = info.Length;
            written = info.LastWriteTimeUtc;
        }

        if (length == _checkedLength && written == _checkedWrite)
        {
            return;
        }

        _overrides = LoadLocked();
        _checkedLength = length;
        _checkedWrite = written;
    }

    private Dictionary<string, Dictionary<string, string>> LoadLocked()
    {
        if (!File.Exists(_path))
        {
            return new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        }

        Dictionary<string, Dictionary<string, string>>? read;

        try
        {
            read = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(File.ReadAllText(_path));
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The translation overrides at '{_path}' could not be read as JSON.", exception);
        }

        Dictionary<string, Dictionary<string, string>> normalized = new(StringComparer.OrdinalIgnoreCase);

        foreach ((string culture, Dictionary<string, string> values) in read ?? new())
        {
            normalized[Normalize(culture)] = new Dictionary<string, string>(values, StringComparer.Ordinal);
        }

        return normalized;
    }

    private void SaveLocked(Dictionary<string, Dictionary<string, string>> current)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(current, Json));

        FileInfo info = new(_path);
        _overrides = current;
        _checkedLength = info.Length;
        _checkedWrite = info.LastWriteTimeUtc;
    }
}
