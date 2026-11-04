using System.Globalization;
using CarbonSim.Engine.Domain;

namespace CarbonSim.Web;

/// <summary>
/// How the screens write money. The engine keeps every amount in one internal unit, which for the
/// Vietnam exercise is the US dollar the trainer deck quotes the collar and penalty in. The host
/// chooses whether the screens show that unit or convert it to Vietnamese dong at the configured
/// rate, and an exercise may name a currency of its own (code, sign and rate) in place of the host's.
/// The conversion lives here, so nothing below the UI ever sees a second currency.
/// </summary>
public sealed class CurrencyDisplay
{
    /// <summary>US dollars per tonne. The exercise's internal unit and the deck's own unit.</summary>
    public const string Usd = "USD";

    /// <summary>Vietnamese dong, shown by converting the internal dollars at <see cref="VndPerUsd"/>.</summary>
    public const string Vnd = "VND";

    /// <summary>A dong rate the training box can change without touching the engine.</summary>
    public const decimal DefaultVndPerUsd = 25_000m;

    /// <summary>The host's currency: dollars as they are, or dong at the configured rate.</summary>
    public CurrencyDisplay(string code, decimal vndPerUsd = DefaultVndPerUsd)
    {
        Code = Normalise(code);
        VndPerUsd = vndPerUsd;
        Rate = IsVnd ? vndPerUsd : 1m;
    }

    private CurrencyDisplay(string code, string? symbol, decimal rate)
    {
        Code = code;
        Symbol = symbol;
        Rate = rate;
        VndPerUsd = rate;
        IsExercise = true;
    }

    /// <summary>What a host that says nothing about currency shows.</summary>
    public static CurrencyDisplay UsdDefault { get; } = new(Usd);

    /// <summary>The ISO code written beside every amount, so a figure is never ambiguous.</summary>
    public string Code { get; }

    /// <summary>The sign written before an amount, where the exercise names one; the host's currency has none.</summary>
    public string? Symbol { get; }

    /// <summary>How many of the shown currency one internal unit is worth.</summary>
    public decimal Rate { get; }

    /// <summary>How many dong one internal (US dollar) unit is worth.</summary>
    public decimal VndPerUsd { get; }

    /// <summary>Whether the exercise named this currency rather than leaving it to the host.</summary>
    public bool IsExercise { get; }

    public bool IsVnd => string.Equals(Code, Vnd, StringComparison.Ordinal);

    /// <summary>The currency a run is shown in: its exercise's own, or else the host's.</summary>
    public static CurrencyDisplay For(Parameters rules, CurrencyDisplay host)
    {
        ArgumentNullException.ThrowIfNull(host);

        return ForExercise(rules) ?? host;
    }

    /// <summary>The currency an exercise names, or null when it leaves the currency to the host.</summary>
    public static CurrencyDisplay? ForExercise(Parameters rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        return rules.CurrencyCode is { } code ? new CurrencyDisplay(code, rules.CurrencySymbol, rules.ExchangeRate) : null;
    }

    /// <summary>Turns an engine amount into the number a screen shows.</summary>
    public decimal ToDisplay(decimal internalAmount) => internalAmount * Rate;

    /// <summary>Turns a number a person typed into the engine's internal unit.</summary>
    public decimal ToInternal(decimal displayAmount) => Rate != 0m ? displayAmount / Rate : displayAmount;

    /// <summary>A whole amount, grouped for the reader, with its currency code.</summary>
    public string Money(decimal internalAmount) => Text(internalAmount, "N0");

    /// <summary>An amount to two decimal places, for figures that carry cents.</summary>
    public string Money2(decimal internalAmount) => Text(internalAmount, "N2");

    /// <summary>
    /// A price per tonne with its code: cents where a shown unit is worth about an engine unit, whole
    /// units where a cent of the engine's unit is less than one of them (dong at any usual rate).
    /// </summary>
    public string Price(decimal internalAmount) => Text(internalAmount, IsVnd || Rate >= 100m ? "N0" : "N2");

    /// <summary>A price that may not exist yet, written as a dash until it does.</summary>
    public string Price(decimal? internalAmount) => internalAmount is { } amount ? Price(amount) : "-";

    /// <summary>"USD" or "VND"; anything else is a configuration mistake the host reports.</summary>
    public static bool IsKnown(string? code) =>
        string.Equals(code?.Trim(), Usd, StringComparison.OrdinalIgnoreCase)
        || string.Equals(code?.Trim(), Vnd, StringComparison.OrdinalIgnoreCase);

    private static string Normalise(string? code) =>
        string.Equals(code?.Trim(), Vnd, StringComparison.OrdinalIgnoreCase) ? Vnd : Usd;

    private string Text(decimal internalAmount, string format) =>
        Symbol + ToDisplay(internalAmount).ToString(format, CultureInfo.CurrentCulture) + " " + Code;
}
