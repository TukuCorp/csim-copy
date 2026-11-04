using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Finance;
using CarbonSim.Engine.Reporting;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Market.Otc;

/// <summary>
/// The over-the-counter market. Only sell-side offers exist, as in the original: a seller picks
/// one or more units to offer allowances or offsets to, a buyer accepts or rejects, and either side
/// can walk away while the offer is pending. Offered to several partners, the first to accept takes
/// it and the other copies are missed. Instruments travel through the same escrow as the
/// order book, so an offer cannot promise what a resting order already holds.
/// </summary>
public sealed class OtcMarket
{
    private readonly Simulation _simulation;
    private readonly List<OtcOffer> _offers = [];

    public OtcMarket(Simulation simulation)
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
                offer.Year,
                offer.GroupId)
            {
                State = offer.State,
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

    /// <summary>Sends an offer to a named unit, setting the offered instruments aside.</summary>
    public OtcOffer Send(Unit seller, Unit buyer, Product product, decimal price, decimal volume) =>
        Send(seller, [buyer], product, price, volume)[0];

    /// <summary>
    /// Sends one offer to several named units at once (audit G3): a copy each, in the order given, all
    /// promising the same instruments, which are set aside once.
    /// </summary>
    public IReadOnlyList<OtcOffer> Send(Unit seller, IReadOnlyList<Unit> buyers, Product product, decimal price, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(buyers);
        TradingWindow.RequireTrading(_simulation);
        RequireOtcAccess();
        RequireUnit(seller, nameof(seller), out Company sellerCompany);

        if (buyers.Count == 0)
        {
            throw new ArgumentException("An offer needs at least one unit to go to.", nameof(buyers));
        }

        if (buyers.Distinct().Count() != buyers.Count)
        {
            throw new ArgumentException("An offer goes to each unit once.", nameof(buyers));
        }

        foreach (Unit buyer in buyers)
        {
            RequireUnit(buyer, nameof(buyers), out _);

            if (ReferenceEquals(seller, buyer))
            {
                throw new ArgumentException($"Unit '{seller.Name}' cannot make an offer to itself.", nameof(buyers));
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

        _simulation.Ledger.Escrow(sellerCompany, product, volume);

        long groupId = _offers.Count + 1;
        List<OtcOffer> sent = [];

        foreach (Unit buyer in buyers)
        {
            OtcOffer offer = new(_offers.Count + 1, seller, buyer, product, price, volume, _simulation.CurrentYear, groupId);
            _offers.Add(offer);
            sent.Add(offer);
        }

        return sent;
    }

    /// <summary>The other copies of an offer still waiting for an answer.</summary>
    private List<OtcOffer> PendingCopies(OtcOffer offer) =>
        [.. _offers.Where(other => other.GroupId == offer.GroupId && !ReferenceEquals(other, offer) && other.State == OtcOfferState.Pending)];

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

        foreach (OtcOffer missed in PendingCopies(offer))
        {
            missed.State = OtcOfferState.Missed;
        }

        return offer;
    }

    /// <summary>
    /// The named buyer turns the offer down. The instruments go back to the seller once no other
    /// partner is left to answer a copy of it.
    /// </summary>
    public OtcOffer Reject(Unit buyer, long offerId)
    {
        OtcOffer offer = Answer(buyer, offerId);

        if (PendingCopies(offer).Count == 0)
        {
            _simulation.Ledger.ReleaseEscrow(offer.Seller.Company, offer.Product, offer.Volume);
        }

        offer.State = OtcOfferState.Rejected;

        return offer;
    }

    /// <summary>The seller withdraws the offer before it is answered, from every partner it went to.</summary>
    public OtcOffer Cancel(Unit seller, long offerId)
    {
        OtcOffer offer = Find(offerId);

        if (!ReferenceEquals(offer.Seller, seller))
        {
            throw new InvalidOperationException(
                $"Offer {offerId} was made by '{offer.Seller.Name}'; only the seller can withdraw it.");
        }

        RequirePending(offer);

        _simulation.Ledger.ReleaseEscrow(offer.Seller.Company, offer.Product, offer.Volume);

        foreach (OtcOffer copy in PendingCopies(offer))
        {
            copy.State = OtcOfferState.Cancelled;
        }

        offer.State = OtcOfferState.Cancelled;

        return offer;
    }

    /// <summary>Withdraws every offer still waiting for an answer, as a trading halt does.</summary>
    public IReadOnlyList<OtcOffer> CancelPending()
    {
        List<OtcOffer> cancelled = Pending.ToList();

        // Copies of one offer share one set of instruments, so each group hands them back once.
        foreach (OtcOffer offer in cancelled.DistinctBy(offer => offer.GroupId))
        {
            _simulation.Ledger.ReleaseEscrow(offer.Seller.Company, offer.Product, offer.Volume);
        }

        foreach (OtcOffer offer in cancelled)
        {
            offer.State = OtcOfferState.Cancelled;
        }

        return cancelled;
    }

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
