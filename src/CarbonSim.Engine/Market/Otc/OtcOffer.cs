using CarbonSim.Engine.Domain;

namespace CarbonSim.Engine.Market.Otc;

/// <summary>
/// A seller's offer to one named unit. Only the buyer it names can accept or reject it, only
/// the seller can withdraw it, and the instruments it promises are set aside the moment it is
/// sent, so they cannot be sold twice while the buyer makes up their mind. An offer sent to several
/// partners is one copy per partner sharing a <see cref="GroupId"/> and one set of instruments.
/// </summary>
public sealed class OtcOffer
{
    internal OtcOffer(long id, Unit seller, Unit buyer, Product product, decimal price, decimal volume, int year, long? groupId = null)
    {
        Id = id;
        GroupId = groupId ?? id;
        Seller = seller;
        Buyer = buyer;
        Product = product;
        Price = price;
        Volume = volume;
        Year = year;
        State = OtcOfferState.Pending;
    }

    public long Id { get; }

    /// <summary>The offer's copies to other partners share this id (the first copy's); a single offer has its own.</summary>
    public long GroupId { get; }

    /// <summary>The virtual year the offer was made in, stamped the way a trade's year is.</summary>
    public int Year { get; }

    public Unit Seller { get; }

    /// <summary>The unit the offer was addressed to; only its company may answer it.</summary>
    public Unit Buyer { get; }

    public Product Product { get; }

    public decimal Price { get; }

    public decimal Volume { get; }

    public OtcOfferState State { get; internal set; }

    public decimal Consideration => Price * Volume;

    public override string ToString() => $"{Seller.Name} offers {Volume} {Product} to {Buyer.Name} at {Price} ({State})";
}
