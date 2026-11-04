namespace CarbonSim.Engine.Market.Otc;

/// <summary>Where a trade offer stands.</summary>
public enum OtcOfferState
{
    /// <summary>Sent to the named buyer, instruments already set aside.</summary>
    Pending,

    Accepted,
    Rejected,

    /// <summary>Withdrawn by the seller before the buyer answered.</summary>
    Cancelled,

    /// <summary>
    /// Sent to several partners and taken by another of them first (catalog `OTCState_Missed`).
    /// Added last so the states already saved keep their numbers.
    /// </summary>
    Missed,
}
