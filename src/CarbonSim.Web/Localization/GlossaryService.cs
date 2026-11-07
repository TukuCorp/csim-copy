using System.Globalization;
using System.Resources;
using System.Text.Json;
using CarbonSim.Web.Resources;

namespace CarbonSim.Web.Localization;

/// <summary>One glossary term as a trainer uploads it: the word and what it means.</summary>
public sealed record GlossaryEntry(string Term, string Definition);

/// <summary>The wire shape of one term in the uploaded file, so a missing or renamed field reads as empty.</summary>
internal sealed class GlossaryLine
{
    public string? Term { get; set; }

    public string? Definition { get; set; }
}

/// <summary>
/// The glossary a trainer uploads (catalog <c>UploadGlossary</c>, admin #39): a JSON file in the app
/// data folder holding each language's terms and definitions, which is what the player glossary
/// shows in place of the shipped wording. With no file, the player glossary reads the shipped
/// resources, so a host that never touches it reads exactly what it always did.
/// </summary>
public sealed class GlossaryService
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private static readonly ResourceManager Neutral = new(typeof(SharedStrings).FullName!, typeof(SharedStrings).Assembly);

    /// <summary>The domain vocabulary, in the order the glossary introduces it.</summary>
    public static IReadOnlyList<string> ShippedTerms { get; } =
    [
        "Allowance",
        "Offset",
        "Cap",
        "FreeAllocation",
        "BauGrowth",
        "ComplianceObligation",
        "LongPosition",
        "ShortPosition",
        "Abatement",
        "Macc",
        "Auction",
        "Exchange",
        "Otc",
        "Surrender",
        "Banking",
        "Penalty",
        "MarginalCost",
        "TradingSystem",
        "Unit",
        "Company",
        "AiUnit",
        "Administrator",
    ];

    private const int MaximumFileBytes = 256 * 1024;
    private const int MaximumTermsPerLanguage = 200;
    private const int MaximumTermLength = 80;
    private const int MaximumDefinitionLength = 800;

    private readonly object _gate = new();
    private readonly string _path;
    private readonly TranslationOverrideService _overrides;
    // A sentinel no file can have, so the first read always loads: with no file there is no glossary of the host's own.
    private long _checkedLength = long.MinValue;
    private DateTime _checkedWrite = DateTime.MinValue;
    private Dictionary<string, List<GlossaryEntry>> _entries = new(StringComparer.OrdinalIgnoreCase);

    public GlossaryService(
        IHostEnvironment environment,
        CarbonSimHostOptions options,
        TranslationOverrideService overrides)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);

        _overrides = overrides ?? throw new ArgumentNullException(nameof(overrides));
        _path = string.IsNullOrWhiteSpace(options.GlossaryFile)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "glossary.json")
            : options.GlossaryFile;
    }

    /// <summary>Where the uploaded glossary lives, so the console page and the tests can say so.</summary>
    public string FilePath => _path;

    /// <summary>The terms a language's glossary shows, or null where the upload carries none for it.</summary>
    public IReadOnlyList<GlossaryEntry>? Entries(string culture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(culture);

        lock (_gate)
        {
            RefreshLocked();

            return _entries.TryGetValue(culture.Trim(), out List<GlossaryEntry>? kept) && kept.Count > 0
                ? [.. kept]
                : null;
        }
    }

    /// <summary>
    /// The glossary as a file a trainer can edit: the uploaded one where there is one, and otherwise
    /// the shipped wording for the languages the host speaks, with the trainer's own translation
    /// overrides laid over it.
    /// </summary>
    public string Download()
    {
        lock (_gate)
        {
            RefreshLocked();

            Dictionary<string, List<GlossaryEntry>> current = _entries.Count > 0
                ? new Dictionary<string, List<GlossaryEntry>>(_entries, StringComparer.OrdinalIgnoreCase)
                : ShippedGlossary();

            return JsonSerializer.Serialize(ToLines(current), Json);
        }
    }

    /// <summary>
    /// Takes an uploaded glossary. The file is untrusted: it is size-capped, parsed, and every
    /// language, term and definition is checked before anything is kept, so a bad upload lists its
    /// problems and leaves the glossary as it was.
    /// </summary>
    public void Upload(string json)
    {
        ArgumentNullException.ThrowIfNull(json);

        if (json.Length > MaximumFileBytes)
        {
            throw new GlossaryFormatException([$"The glossary file is larger than {MaximumFileBytes / 1024} kB."]);
        }

        (Dictionary<string, List<GlossaryEntry>> normalized, List<string> errors) = Parse(json);

        if (errors.Count > 0)
        {
            throw new GlossaryFormatException(errors);
        }

        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(ToLines(normalized), Json));

            FileInfo info = new(_path);
            _entries = normalized;
            _checkedLength = info.Length;
            _checkedWrite = info.LastWriteTimeUtc;
        }
    }

    private Dictionary<string, List<GlossaryEntry>> ShippedGlossary()
    {
        Dictionary<string, List<GlossaryEntry>> glossary = new(StringComparer.OrdinalIgnoreCase);

        foreach (string culture in new[] { CarbonSimCultures.Default, CarbonSimCultures.Vietnamese })
        {
            CultureInfo info = CultureInfo.GetCultureInfo(culture);
            List<GlossaryEntry> terms = [];

            foreach (string term in ShippedTerms)
            {
                string name = _overrides.Get($"GlossaryTerm_{term}", culture)
                    ?? Neutral.GetString($"GlossaryTerm_{term}", info)
                    ?? term;
                string definition = _overrides.Get($"Glossary_{term}", culture)
                    ?? Neutral.GetString($"Glossary_{term}", info)
                    ?? string.Empty;

                if (definition.Length > 0)
                {
                    terms.Add(new GlossaryEntry(name, definition));
                }
            }

            glossary[culture] = terms;
        }

        return glossary;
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

        _entries = new Dictionary<string, List<GlossaryEntry>>(StringComparer.OrdinalIgnoreCase);

        if (length >= 0)
        {
            _entries = Parse(File.ReadAllText(_path)).Parsed;
        }

        _checkedLength = length;
        _checkedWrite = written;
    }

    private static Dictionary<string, List<GlossaryLine>> ToLines(Dictionary<string, List<GlossaryEntry>> glossary) =>
        glossary.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.Select(entry => new GlossaryLine { Term = entry.Term, Definition = entry.Definition }).ToList(),
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads a glossary file: one language's list of terms under each code. Every problem is
    /// collected rather than thrown on the first, so a trainer sees the whole list at once.
    /// </summary>
    private (Dictionary<string, List<GlossaryEntry>> Parsed, List<string> Errors) Parse(string json)
    {
        Dictionary<string, List<GlossaryEntry>> parsed = new(StringComparer.OrdinalIgnoreCase);
        List<string> errors = [];
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            return (parsed, [$"That file is not a glossary of languages and terms: {exception.Message}"]);
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return (parsed, ["A glossary file is an object of language codes, each holding its terms."]);
            }

            List<JsonProperty> languages = [.. document.RootElement.EnumerateObject()];

            if (languages.Count == 0)
            {
                errors.Add("A glossary needs at least one language.");
            }

            foreach (JsonProperty language in languages)
            {
                string culture = language.Name;

                if (!_overrides.Languages().Contains(culture, StringComparer.OrdinalIgnoreCase))
                {
                    errors.Add($"'{culture}' is not a language the host offers.");
                    continue;
                }

                if (language.Value.ValueKind != JsonValueKind.Array)
                {
                    errors.Add($"'{culture}' is not a list of terms.");
                    continue;
                }

                List<JsonElement> items = [.. language.Value.EnumerateArray()];

                if (items.Count == 0)
                {
                    errors.Add($"'{culture}' has no terms.");
                    continue;
                }

                if (items.Count > MaximumTermsPerLanguage)
                {
                    errors.Add($"'{culture}' has more than {MaximumTermsPerLanguage} terms.");
                    continue;
                }

                List<GlossaryEntry> terms = [];
                HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

                foreach (JsonElement item in items)
                {
                    string term = Field(item, "term");
                    string definition = Field(item, "definition");

                    if (term.Length is 0 or > MaximumTermLength)
                    {
                        errors.Add($"'{culture}' has a term that is empty or longer than {MaximumTermLength} characters.");
                        continue;
                    }

                    if (definition.Length is 0 or > MaximumDefinitionLength)
                    {
                        errors.Add($"The definition of '{term}' in '{culture}' is empty or longer than {MaximumDefinitionLength} characters.");
                        continue;
                    }

                    if (!seen.Add(term))
                    {
                        errors.Add($"'{culture}' defines '{term}' twice.");
                        continue;
                    }

                    terms.Add(new GlossaryEntry(term, definition));
                }

                parsed[culture.ToLowerInvariant()] = terms;
            }
        }

        return (parsed, errors);
    }

    private static string Field(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object
            && (item.TryGetProperty(name, out JsonElement value) || item.TryGetProperty(Upper(name), out value))
            && value.ValueKind == JsonValueKind.String
                ? (value.GetString() ?? string.Empty).Trim()
                : string.Empty;

    /// <summary>The same field written the other way round, so a hand-edited file is read either way.</summary>
    private static string Upper(string name) => char.ToUpperInvariant(name[0]) + name[1..];
}

/// <summary>What is wrong with an uploaded glossary, every problem at once rather than the first.</summary>
public sealed class GlossaryFormatException : Exception
{
    public GlossaryFormatException(IReadOnlyList<string> errors)
        : base(string.Join(" ", errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}
