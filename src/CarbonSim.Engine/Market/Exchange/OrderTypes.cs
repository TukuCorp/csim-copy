namespace CarbonSim.Engine.Market.Exchange;

public enum OrderSide
{
    Buy,
    Sell,
}

/// <summary>
/// How an order works the book: a limit order names its price, a market order takes whatever
/// is there, and a stop order waits for the price to cross it before going to market.
/// </summary>
public enum OrderKind
{
    Limit,
    Market,
    StopLoss,
}

/// <summary>
/// Whether an order may be partly served ("Partial fills accepted" in the original) or has to
/// be served in full; and whether what is not served at once may rest. Two switches, four
/// combinations: partial and resting (the default), partial and immediate-or-cancel, whole and
/// immediate (fill or kill), and whole and resting (all-or-none, which waits on the book for one
/// counterparty that can take the lot).
/// </summary>
public enum FillPolicy
{
    AllowPartial,

    /// <summary>Whole in one counterparty, and killed rather than rested when none is there now.</summary>
    FillOrKill,

    /// <summary>Partial fills accepted, and whatever does not cross at once is cancelled.</summary>
    ImmediateOrCancel,

    /// <summary>
    /// Whole in one counterparty, and the order rests until one arrives (deck s16: without partial
    /// fills an order matches only one same-size counterparty).
    /// </summary>
    AllOrNone,
}

public enum OrderStatus
{
    Open,
    PartiallyFilled,
    Filled,
    Cancelled,
}
