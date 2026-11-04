using CarbonSim.Engine.Domain;

namespace CarbonSim.Engine.Compliance;

/// <summary>
/// What a human company has said it will surrender for a year when surrender is manual. The year
/// end surrenders this much and no more, so a company that sets nothing surrenders nothing. A bank
/// amount, when set, is the most it keeps of what is left; null leaves banking automatic up to the cap.
/// </summary>
public sealed record SurrenderInstruction(Company Company, int Year, decimal Allowances, decimal Offsets, decimal? Bank = null);

/// <summary>
/// What the year end would surrender for a company if it ran now, and what that would cost. The year
/// end acts on the same plan, so the penalty a player is warned about is the one the year end charges.
/// </summary>
/// <param name="Manual">True when this company surrenders only what it has set.</param>
/// <param name="HasInstruction">True when the company has set a surrender for the year.</param>
/// <param name="OffsetsAvailable">Offsets the year may count, held and inside the usage limit.</param>
/// <param name="AllowancesAvailable">Allowances of the year's vintage and older.</param>
/// <param name="Offsets">Offsets that would be surrendered.</param>
/// <param name="Allowances">Allowances that would be surrendered.</param>
/// <param name="Bank">The bank amount the company has set, or null where banking is automatic.</param>
/// <param name="Banked">Allowances the year end would bank: what is left, up to the cap and the bank amount.</param>
public sealed record SurrenderPlan(
    Company Company,
    int Year,
    bool Manual,
    bool HasInstruction,
    decimal Obligation,
    decimal OffsetsAvailable,
    decimal AllowancesAvailable,
    decimal Offsets,
    decimal Allowances,
    decimal Shortfall,
    decimal EstimatedPenalty,
    decimal? Bank,
    decimal Banked)
{
    /// <summary>Offsets the year end would leave the company for the next year, after the carry-over limit.</summary>
    public decimal OffsetsCarriedOver { get; init; }

    /// <summary>Held for the year less what it emits: positive is long, as on every screen.</summary>
    public decimal ResultingPosition => OffsetsAvailable + AllowancesAvailable - Obligation;
}
