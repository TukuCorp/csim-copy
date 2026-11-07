using System.Text.Json;

namespace CarbonSim.Web.Currency;

/// <summary>
/// One money an exercise can be played in: the ISO code the run carries, the sign the screens put
/// beside an amount, and how many decimals a price per tonne is shown to.
/// </summary>
public sealed record ExerciseCurrency(string Code, string Symbol, int Decimals)
{
    /// <summary>How the console lists it: the code, then the sign where it has one.</summary>
    public string Label => string.IsNullOrWhiteSpace(Symbol) ? Code : $"{Code} ({Symbol})";
}

/// <summary>
/// The currencies the console offers the setup screen (admin #38). Kept in a JSON file in the app
/// data folder beside the translation overrides, so the trainer can add a currency without a
/// rebuild and the file is re-read whenever it changes. With no file, the two the host has always
/// spoken - dollars and dong - are the list, which is what keeps every existing exercise as it was.
/// </summary>
public sealed class ExerciseCurrencyCatalog
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static readonly IReadOnlyList<ExerciseCurrency> Shipped =
    [
        new(CurrencyDisplay.Usd, "$", 2),
        new(CurrencyDisplay.Vnd, "\u20AB", 0),
    ];

    private readonly object _gate = new();
    private readonly string _path;
    // A sentinel no file can have, so the first read always loads: with no file the shipped pair is the list.
    private long _checkedLength = long.MinValue;
    private DateTime _checkedWrite = DateTime.MinValue;
    private List<ExerciseCurrency> _entries = [];

    public ExerciseCurrencyCatalog(IHostEnvironment environment, CarbonSimHostOptions options)
    {
        ArgumentNullException.ThrowIfNull(environment);
        ArgumentNullException.ThrowIfNull(options);

        _path = string.IsNullOrWhiteSpace(options.CurrenciesFile)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "currencies.json")
            : options.CurrenciesFile;
    }

    /// <summary>Where the list lives, so the console page and the tests can say so.</summary>
    public string FilePath => _path;

    /// <summary>Every currency an exercise may be set to, dollars first then alphabetical.</summary>
    public IReadOnlyList<ExerciseCurrency> Entries()
    {
        lock (_gate)
        {
            RefreshLocked();

            return [.. _entries];
        }
    }

    /// <summary>The currency with this code, or null when the list does not carry it.</summary>
    public ExerciseCurrency? Find(string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        string wanted = code.Trim();

        return Entries().FirstOrDefault(entry => string.Equals(entry.Code, wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Adds a currency to the list the setup offers.</summary>
    public Task<ExerciseCurrency> AddAsync(string code, string symbol, int decimals)
    {
        ExerciseCurrency currency = Validate(code, symbol, decimals);

        lock (_gate)
        {
            List<ExerciseCurrency> current = LoadLocked();

            if (current.Any(entry => string.Equals(entry.Code, currency.Code, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException($"The list already carries {currency.Code}.", nameof(code));
            }

            current.Add(currency);
            SaveLocked(current);
        }

        return Task.FromResult(currency);
    }

    /// <summary>Changes the sign or the decimals of a currency the list already carries.</summary>
    public Task UpdateAsync(string code, string symbol, int decimals)
    {
        ExerciseCurrency currency = Validate(code, symbol, decimals);

        lock (_gate)
        {
            List<ExerciseCurrency> current = LoadLocked();
            int index = current.FindIndex(entry => string.Equals(entry.Code, currency.Code, StringComparison.OrdinalIgnoreCase));

            if (index < 0)
            {
                throw new ArgumentException($"The list does not carry {currency.Code}.", nameof(code));
            }

            current[index] = current[index] with { Symbol = currency.Symbol, Decimals = currency.Decimals };
            SaveLocked(current);
        }

        return Task.CompletedTask;
    }

    /// <summary>
    /// Takes a currency off the list. A currency a saved or a live run is played in cannot go: the
    /// exercise would be left holding a code nothing knows, so the refusal names it instead.
    /// </summary>
    public Task RemoveAsync(string code, IReadOnlyCollection<string> inUse)
    {
        ArgumentNullException.ThrowIfNull(inUse);

        string wanted = RequireCode(code);

        lock (_gate)
        {
            List<ExerciseCurrency> current = LoadLocked();

            if (!current.Any(entry => string.Equals(entry.Code, wanted, StringComparison.OrdinalIgnoreCase)))
            {
                throw new ArgumentException($"The list does not carry {wanted}.", nameof(code));
            }

            if (inUse.Contains(wanted, StringComparer.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"{wanted} is in use by a saved or live run, so it cannot be removed.");
            }

            if (current.Count == 1)
            {
                throw new InvalidOperationException("An exercise needs a currency, so the last one cannot be removed.");
            }

            current.RemoveAll(entry => string.Equals(entry.Code, wanted, StringComparison.OrdinalIgnoreCase));
            SaveLocked(current);
        }

        return Task.CompletedTask;
    }

    private static string RequireCode(string? code)
    {
        string trimmed = code?.Trim().ToUpperInvariant() ?? string.Empty;

        if (trimmed.Length is < 2 or > 8 || !trimmed.All(char.IsAsciiLetter))
        {
            throw new ArgumentException("A currency code is two to eight letters, such as USD.", nameof(code));
        }

        return trimmed;
    }

    private static ExerciseCurrency Validate(string? code, string? symbol, int decimals)
    {
        string trimmed = RequireCode(code);
        string sign = symbol?.Trim() ?? string.Empty;

        if (sign.Length > 4)
        {
            throw new ArgumentException("A currency sign is at most four characters.", nameof(symbol));
        }

        if (decimals is < 0 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(decimals), decimals, "A price is shown to nought to four decimals.");
        }

        return new ExerciseCurrency(trimmed, sign, decimals);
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

        _entries = LoadLocked();
        _checkedLength = length;
        _checkedWrite = written;
    }

    private List<ExerciseCurrency> LoadLocked()
    {
        if (!File.Exists(_path))
        {
            return [.. Shipped];
        }

        List<ExerciseCurrency>? read;

        try
        {
            read = JsonSerializer.Deserialize<List<ExerciseCurrency>>(File.ReadAllText(_path));
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException($"The currency list at '{_path}' could not be read as JSON.", exception);
        }

        return read is { Count: > 0 } ? read : [.. Shipped];
    }

    private void SaveLocked(List<ExerciseCurrency> current)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        File.WriteAllText(_path, JsonSerializer.Serialize(current, Json));

        FileInfo info = new(_path);
        _entries = current;
        _checkedLength = info.Length;
        _checkedWrite = info.LastWriteTimeUtc;
    }
}
