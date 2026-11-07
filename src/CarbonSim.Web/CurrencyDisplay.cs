using System.Globalization;

namespace CarbonSim.Web;

/// <summary>
/// How the screens write money. The engine keeps every amount in one internal unit, which for the
/// Vietnam exercise is the US dollar the trainer deck quotes the collar and penalty in; the host
/// chooses whether the screens show that unit or convert it to Vietnamese dong at the configured
/// rate. The conversion lives here, so nothing below the UI ever sees a second currency.
/// </summary>
public sealed class CurrencyDisplay
{
    /// <summary>US dollars per tonne. The internal unit the deck quotes.</summary>
    public const string Usd = "USD";

    /// <summary>Vietnamese dong, shown by converting the internal dollars at the configured rate.</summary>
    public const string Vnd = "VND";

    /// <summary>A dong rate the training box can change without touching the engine.</summary>
    public const decimal DefaultVndPerUsd = 25_000m;

    public CurrencyDisplay(string code, decimal vndPerUsd = DefaultVndPerUsd)
    {
        Code = Normalise(code);
        VndPerUsd = vndPerUsd;
        Symbol = Code == Vnd ? "\u20AB" : "$";
        Decimals = Code == Vnd ? 0 : 2;
    }

    private CurrencyDisplay(string code, string symbol, int decimals)
    {
        Code = code;
        Symbol = symbol;
        VndPerUsd = 1m;
        Decimals = decimals;
    }

    /// <summary>What a host that says nothing about currency shows.</summary>
    public static CurrencyDisplay UsdDefault { get; } = new(Usd);

    /// <summary>The ISO code written beside every amount, so a figure is never ambiguous.</summary>
    public string Code { get; }

    /// <summary>The sign the setup shows beside the code; empty means the code stands on its own.</summary>
    public string Symbol { get; }

    /// <summary>How many decimals a price per tonne carries: the console's setting for the currency.</summary>
    public int Decimals { get; }

    /// <summary>How many dong one internal (US dollar) unit is worth.</summary>
    public decimal VndPerUsd { get; }

    public bool IsVnd => string.Equals(Code, Vnd, StringComparison.Ordinal);

    /// <summary>
    /// Money of one exercise: the code and symbol the run carries. Amounts are already in that
    /// currency, so nothing converts; the host dollar/dong conversion stays a display choice
    /// for runs that still play in dollars.
    /// </summary>
    public static CurrencyDisplay ForExercise(string? code, string? symbol, int? decimals = null)
    {
        string trimmed = code?.Trim() ?? string.Empty;
        string resolved = string.IsNullOrEmpty(trimmed) ? Usd : trimmed;

        return new CurrencyDisplay(
            resolved,
            symbol?.Trim() ?? string.Empty,
            decimals ?? (string.Equals(resolved, Vnd, StringComparison.OrdinalIgnoreCase) ? 0 : 2));
    }

    /// <summary>Turns an engine amount into the number a screen shows.</summary>
    public decimal ToDisplay(decimal internalAmount) => IsVnd ? internalAmount * VndPerUsd : internalAmount;

    /// <summary>Turns a number a person typed into the engine internal unit.</summary>
    public decimal ToInternal(decimal displayAmount) =>
        IsVnd && VndPerUsd != 0m ? displayAmount / VndPerUsd : displayAmount;

    /// <summary>A whole amount, grouped for the reader, with its currency code.</summary>
    public string Money(decimal internalAmount) => Text(internalAmount, "N0");

    /// <summary>An amount to two decimal places, for figures that carry cents.</summary>
    public string Money2(decimal internalAmount) => Text(internalAmount, "N2");

    /// <summary>A price per tonne with its code: cents in dollars, whole dong in dong.</summary>
    public string Price(decimal internalAmount) => Text(internalAmount, "N" + Decimals.ToString(CultureInfo.InvariantCulture));

    /// <summary>USD or VND; anything else is a configuration mistake the host reports.</summary>
    public static bool IsKnown(string? code) =>
        string.Equals(code?.Trim(), Usd, StringComparison.OrdinalIgnoreCase)
        || string.Equals(code?.Trim(), Vnd, StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string? code) =>
        string.Equals(code?.Trim(), Vnd, StringComparison.OrdinalIgnoreCase) ? Vnd : Usd;

    private string Text(decimal internalAmount, string format) =>
        ToDisplay(internalAmount).ToString(format, CultureInfo.CurrentCulture) + " " + Code;
}
