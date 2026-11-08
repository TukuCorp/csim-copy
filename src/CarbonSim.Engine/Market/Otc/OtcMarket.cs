using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Market.Otc;

/// <summary>
/// The over-the-counter market. Only sell-side offers exist, as in the original: a seller picks
/// a unit to offer allowances or offsets to, the buyer accepts or rejects, and either side can
/// walk away while the offer is pending. Instruments travel through the same escrow as the
/// order book, so an offer cannot promise what a resting order already holds.
/// </summary>
public sealed class OtcMarket
{
    private readonly ISystemScope _simulation;
    private readonly List<OtcOffer> _offers = [];

    public OtcMarket(ISystemScope simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        _simulation = simulation;
    }

    /// <summary>
    /// Puts back every offer in the order it was made, with the state it was left in. An offer
    /// that is still pending is still holding its seller's escrow, and one that was accepted is
    /// part of the run's history, so both are put back rather than dropped.
    /// </summary>
    internal void Restore(OtcMarketSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _offers.Clear();

        foreach (OtcOfferSnapshot offer in snapshot.Offers)
        {
            _offers.Add(new OtcOffer(
                offer.Id,
                _simulation.FindUnit(offer.SellerUnitId),
                _simulation.FindUnit(offer.BuyerUnitId),
                offer.Product.ToProduct(),
                offer.Price,
                offer.Volume,
                offer.Year)
            {
                State = offer.State,
                GroupId = offer.GroupId,
            });
        }
    }

    /// <summary>Every offer ever made, in the order it was made.</summary>
    public IReadOnlyList<OtcOffer> Offers => _offers;

    /// <summary>Offers still waiting for an answer.</summary>
    public IReadOnlyList<OtcOffer> Pending => [.. _offers.Where(offer => offer.State == OtcOfferState.Pending)];

    /// <summary>
    /// The highest price among the open offers for a product that a company can see, or null when it
    /// sees none. An offer is addressed to one buyer, so only its seller and that buyer see it: another
    /// company's offer never shows. Assumption: the OTC market here is offers made by sellers, with no
    /// bids of its own, so the strip's best bid reads the highest price still asked in the offers the
    /// company is a party to.
    /// </summary>
    public decimal? BestBidFor(Product product, Company viewer) =>
        PendingFor(viewer).Where(offer => offer.Product == product).Max(offer => (decimal?)offer.Price);

    /// <summary>The pending offers a company is a party to, either as seller or as buyer.</summary>
    public IReadOnlyList<OtcOffer> PendingFor(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return
        [
            .. Pending.Where(offer =>
                ReferenceEquals(offer.Seller.Company, company) || ReferenceEquals(offer.Buyer.Company, company))
        ];
    }

    /// <summary>Sends an offer to one named unit, setting the offered instruments aside.</summary>
    public OtcOffer Send(Unit seller, Unit buyer, Product product, decimal price, decimal volume) =>
        Send(seller, [buyer], product, price, volume)[0];

    /// <summary>
    /// Sends one offer to several named units at once. Each partner gets a pending offer of its own, all
    /// in one group, and the instruments are set aside once: the first to accept takes the lot and the
    /// rest are missed (catalog `OTCState_Missed`).
    /// </summary>
    public IReadOnlyList<OtcOffer> Send(Unit seller, IReadOnlyList<Unit> buyers, Product product, decimal price, decimal volume)
    {
        TradingWindow.RequireTrading(_simulation);
        RequireOtcAccess();
        RequireUnit(seller, nameof(seller), out Company sellerCompany);

        ArgumentNullException.ThrowIfNull(buyers, nameof(buyers));

        if (buyers.Count == 0)
        {
            throw new ArgumentException("An offer needs at least one partner.", nameof(buyers));
        }

        if (buyers.Distinct().Count() != buyers.Count)
        {
            throw new ArgumentException("An offer names each partner once.", nameof(buyers));
        }

        foreach (Unit buyer in buyers)
        {
            RequireUnit(buyer, nameof(buyers), out _);

            if (ReferenceEquals(seller, buyer))
            {
                throw new ArgumentException($"Unit '{seller.Name}' cannot make an offer to itself.", nameof(buyers));
            }

            // Each system has its own OTC desk and its own instruments, so an offer to a company in
            // another system would promise a tonne that side cannot hold.
            if (!ReferenceEquals(buyer.Company.System, seller.Company.System))
            {
                throw new ArgumentException(
                    $"Unit '{buyer.Name}' complies in trading system '{buyer.Company.System.Name}', so it cannot take an offer from '{seller.Name}' in '{seller.Company.System.Name}'.",
                    nameof(buyers));
            }

            // OTC is between people (overview video; glossary, OTC): a bot never answers an offer, so one
            // addressed to it would only hold the seller's instruments until the halt cancelled it.
            if (buyer.Company.Owner.Kind == PlayerKind.Ai)
            {
                throw new InvalidOperationException($"Unit '{buyer.Name}' is an AI unit, and OTC offers go to other players only.");
            }
        }

        if (price <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(price), price, "An offer price must be greater than zero.");
        }

        if (volume <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "An offer volume must be greater than zero.");
        }

        Lots.RequireWholeTonnes(volume, nameof(volume));

        _simulation.Ledger.Escrow(sellerCompany, product, volume);

        long group = _offers.Count + 1L;
        List<OtcOffer> offers = [];

        foreach (Unit buyer in buyers)
        {
            OtcOffer offer = new(_offers.Count + 1, seller, buyer, product, price, volume, _simulation.CurrentYear)
            {
                GroupId = group,
            };
            _offers.Add(offer);
            offers.Add(offer);
        }

        return offers;
    }

    /// <summary>The named buyer takes the offer: instruments and money change hands.</summary>
    public OtcOffer Accept(Unit buyer, long offerId)
    {
        TradingWindow.RequireTrading(_simulation);
        RequireOtcAccess();

        OtcOffer offer = Answer(buyer, offerId);

        _simulation.Cash.Withdraw(
            offer.Buyer.Company,
            offer.Consideration,
            CashCategory.OtcPurchase,
            $"{offer.Volume} {offer.Product} from {offer.Seller.Name}");
        _simulation.Cash.Deposit(
            offer.Seller.Company,
            offer.Consideration,
            CashCategory.InstrumentSale,
            $"{offer.Volume} {offer.Product} to {offer.Buyer.Name}");
        _simulation.Ledger.SettleEscrow(offer.Seller.Company, offer.Buyer.Company, offer.Product, offer.Volume);
        _simulation.Journal.Record(
            TradeChannel.Otc,
            offer.Product,
            offer.Price,
            offer.Volume,
            offer.Buyer.Company,
            offer.Seller.Company);
        offer.State = OtcOfferState.Accepted;

        foreach (OtcOffer sibling in PendingInGroup(offer))
        {
            sibling.State = OtcOfferState.Missed;
        }

        return offer;
    }

    /// <summary>The named buyer turns the offer down; the instruments go back to the seller.</summary>
    public OtcOffer Reject(Unit buyer, long offerId)
    {
        OtcOffer offer = Answer(buyer, offerId);

        offer.State = OtcOfferState.Rejected;

        // The other partners may still take it, so the instruments stay set aside until none can.
        if (!PendingInGroup(offer).Any())
        {
            _simulation.Ledger.ReleaseEscrow(offer.Seller.Company, offer.Product, offer.Volume);
        }

        return offer;
    }

    /// <summary>The seller withdraws the offer before it is answered.</summary>
    public OtcOffer Cancel(Unit seller, long offerId)
    {
        OtcOffer offer = Find(offerId);

        if (!ReferenceEquals(offer.Seller, seller))
        {
            throw new InvalidOperationException(
                $"Offer {offerId} was made by '{offer.Seller.Name}'; only the seller can withdraw it.");
        }

        RequirePending(offer);

        List<OtcOffer> pending = [.. PendingInGroup(offer)];

        foreach (OtcOffer sibling in pending)
        {
            sibling.State = OtcOfferState.Cancelled;
        }

        _simulation.Ledger.ReleaseEscrow(offer.Seller.Company, offer.Product, offer.Volume);

        return offer;
    }

    /// <summary>Withdraws every offer still waiting for an answer, as a trading halt does.</summary>
    public IReadOnlyList<OtcOffer> CancelPending()
    {
        List<OtcOffer> cancelled = Pending.ToList();

        foreach (IGrouping<long, OtcOffer> group in cancelled.GroupBy(GroupIdOf))
        {
            foreach (OtcOffer offer in group)
            {
                offer.State = OtcOfferState.Cancelled;
            }

            OtcOffer first = group.First();
            _simulation.Ledger.ReleaseEscrow(first.Seller.Company, first.Product, first.Volume);
        }

        return cancelled;
    }

    /// <summary>The pending partners of the same offer: one send's copies, whichever of them answered first.</summary>
    private IEnumerable<OtcOffer> PendingInGroup(OtcOffer offer) =>
        _offers.Where(candidate => candidate.State == OtcOfferState.Pending && GroupIdOf(candidate) == GroupIdOf(offer));

    /// <summary>One send's number; a saved offer from before groups existed is a group of its own.</summary>
    private static long GroupIdOf(OtcOffer offer) => offer.GroupId > 0L ? offer.GroupId : offer.Id;

    private void RequireOtcAccess()
    {
        if (!_simulation.Rules.OtcAccess)
        {
            throw new TradeRefusedException(TradeRefusal.MarketClosed, "The OTC market is not open in this exercise.");
        }
    }

    private OtcOffer Answer(Unit buyer, long offerId)
    {
        OtcOffer offer = Find(offerId);

        if (!ReferenceEquals(offer.Buyer, buyer))
        {
            throw new InvalidOperationException(
                $"Offer {offerId} was sent to '{offer.Buyer.Name}'; only the named buyer can answer it.");
        }

        RequirePending(offer);

        return offer;
    }

    private OtcOffer Find(long offerId)
    {
        return _offers.FirstOrDefault(offer => offer.Id == offerId)
            ?? throw new KeyNotFoundException($"This market has no offer {offerId}.");
    }

    private static void RequirePending(OtcOffer offer)
    {
        if (offer.State != OtcOfferState.Pending)
        {
            throw new InvalidOperationException($"Offer {offer.Id} has already been {offer.State.ToString().ToLowerInvariant()}.");
        }
    }

    private void RequireUnit(Unit unit, string parameterName, out Company company)
    {
        ArgumentNullException.ThrowIfNull(unit, parameterName);

        company = unit.Company;

        if (company.Units.All(candidate => !ReferenceEquals(candidate, unit)))
        {
            throw new ArgumentException($"Unit '{unit.Name}' is not part of this simulation.", parameterName);
        }
    }
}
