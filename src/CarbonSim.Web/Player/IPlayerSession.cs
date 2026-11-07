using CarbonSim.Engine.Run;

namespace CarbonSim.Web.Player;

/// <summary>
/// What a screen asks of the host: a snapshot of the run, and the owner-checked actions a player
/// may take. The implementation reads the engine behind the run's gate and sends every action
/// through the same registry the SignalR hub uses, so a component never mutates the engine itself.
/// </summary>
public interface IPlayerSession
{
    /// <summary>The runs on offer, newest first, for the waiting screen.</summary>
    Task<IReadOnlyList<RunSummary>> RunsAsync(CancellationToken cancellationToken = default);

    /// <summary>The signed-in account's identity, or null when nobody is signed in.</summary>
    Task<string?> CurrentActorAsync(CancellationToken cancellationToken = default);

    /// <summary>Who is at the front door, and where they should go next.</summary>
    Task<FrontDoorView> FrontDoorAsync(CancellationToken cancellationToken = default);

    /// <summary>The view for the signed-in player's company, or null when there is nothing to show.</summary>
    Task<PlayerView?> ForPlayerAsync(Guid simulationId, CancellationToken cancellationToken = default);

    Task PlaceBidAsync(Guid simulationId, int unitId, int vintage, decimal price, decimal volume, CancellationToken cancellationToken = default);

    Task<OrderOutcome> PlaceOrderAsync(
        Guid simulationId,
        int unitId,
        string product,
        string side,
        string kind,
        decimal volume,
        decimal? price,
        decimal? stopPrice,
        string fillPolicy,
        CancellationToken cancellationToken = default);

    Task CancelOrderAsync(Guid simulationId, int unitId, long orderId, CancellationToken cancellationToken = default);

    /// <summary>Puts one of the company's units on AutoTrade or takes it off, where the exercise allows it.</summary>
    Task SetAutoTradeAsync(Guid simulationId, int unitId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sets what the company surrenders for the live year, where surrender is manual, and the most it
    /// banks of what is left; a null bank leaves banking automatic up to the cap.
    /// </summary>
    Task SetSurrenderAsync(Guid simulationId, decimal allowances, decimal offsets, decimal? bank, CancellationToken cancellationToken = default);

    /// <summary>Takes one of the company's units out of service for the live year.</summary>
    Task ShutdownUnitAsync(Guid simulationId, int unitId, CancellationToken cancellationToken = default);

    /// <summary>Withdraws one of the company's bids from the auction that is open.</summary>
    Task CancelBidAsync(Guid simulationId, int bidId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves allowances or offsets between two units of the caller's own company, which changes which
    /// unit's share of the company's holdings each tonne is.
    /// </summary>
    Task TransferHoldingsAsync(Guid simulationId, int fromUnitId, int toUnitId, string product, decimal volume, CancellationToken cancellationToken = default);

    Task ImplementAbatementAsync(Guid simulationId, int unitId, int optionIndex, CancellationToken cancellationToken = default);

    Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, int buyerUnitId, string product, decimal price, decimal volume, CancellationToken cancellationToken = default);

    /// <summary>Sends one offer to several partners at once; the first to accept takes it.</summary>
    Task SendOtcOfferAsync(Guid simulationId, int sellerUnitId, IReadOnlyList<int> buyerUnitIds, string product, decimal price, decimal volume, CancellationToken cancellationToken = default);

    /// <summary>Withdraws one of the company's own offers before it is answered.</summary>
    Task CancelOtcOfferAsync(Guid simulationId, long offerId, CancellationToken cancellationToken = default);

    Task AnswerOtcOfferAsync(Guid simulationId, int buyerUnitId, long offerId, bool accept, CancellationToken cancellationToken = default);

    Task PostMessageAsync(Guid simulationId, string text, CancellationToken cancellationToken = default);
}
