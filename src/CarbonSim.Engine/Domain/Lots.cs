namespace CarbonSim.Engine.Domain;

/// <summary>
/// The market's lot size. The glossary defines one tonne as the smallest quantity of a compliance
/// instrument that can be ordered, traded, surrendered or banked, and the original's own message
/// catalog carries "Only whole numbers"; every channel checks the same thing here.
/// </summary>
public static class Lots
{
    public const string WholeTonnesMessage =
        "Only whole tonnes can be ordered, traded, surrendered or banked: the minimum lot is one tonne.";

    /// <summary>Refuses anything but a whole number of tonnes, naming the offending argument.</summary>
    public static void RequireWholeTonnes(decimal volume, string parameterName)
    {
        if (volume != decimal.Truncate(volume))
        {
            throw new ArgumentOutOfRangeException(parameterName, volume, WholeTonnesMessage);
        }
    }
}
