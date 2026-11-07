using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Market;

/// <summary>
/// What each company holds, per product. Instruments are either available or escrowed against
/// a resting order or a trade offer, which is what stops the same allowances being promised
/// twice. Emission reductions, transfers and settlements all move balances here.
/// </summary>
public sealed class AllowanceLedger
{
    private readonly ISystemScope _simulation;
    private readonly Dictionary<(int CompanyId, Product Product), decimal> _available = [];
    private readonly Dictionary<(int CompanyId, Product Product), decimal> _escrowed = [];

    // Offsets remember the system that issued them, because a system may let a company count offsets
    // from elsewhere only up to its own share of the obligation (Parameters.OffsetsFromOtherSystemsLimit)
    // and the system report shows the two pools and their prices apart. Allowances never cross systems.
    private readonly Dictionary<(int CompanyId, int OriginSystemId), decimal> _offsetAvailable = [];
    private readonly Dictionary<(int CompanyId, int OriginSystemId), decimal> _offsetEscrowed = [];
    private readonly HashSet<int> _grantedYears = [];

    internal AllowanceLedger(ISystemScope simulation)
    {
        _simulation = simulation;
    }

    /// <summary>
    /// Every balance the ledger is holding, free and escrowed, plus the years whose free
    /// allocation has already been handed out. Escrow is part of the picture: it is what a
    /// restored order book and offer list are still counting on.
    /// </summary>
    internal AllowanceLedgerSnapshot ToSnapshot()
    {
        return new AllowanceLedgerSnapshot(
            [.. Balances(_available), .. OffsetBalances(_offsetAvailable)],
            [.. Balances(_escrowed), .. OffsetBalances(_offsetEscrowed)],
            [.. _grantedYears.Order()]);
    }

    /// <summary>Puts back the balances and the granted years a snapshot was taken with.</summary>
    internal void Restore(AllowanceLedgerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _available.Clear();
        _escrowed.Clear();
        _offsetAvailable.Clear();
        _offsetEscrowed.Clear();
        _grantedYears.Clear();

        foreach (LedgerBalanceSnapshot balance in snapshot.Available)
        {
            Store(balance, _available, _offsetAvailable);
        }

        foreach (LedgerBalanceSnapshot balance in snapshot.Escrowed)
        {
            Store(balance, _escrowed, _offsetEscrowed);
        }

        foreach (int year in snapshot.GrantedYears)
        {
            _grantedYears.Add(year);
        }
    }

    public decimal Available(Company company, Product product) =>
        product.IsOffset ? OffsetBalance(_offsetAvailable, company, null) : Balance(_available, company, product);

    public decimal Escrowed(Company company, Product product) =>
        product.IsOffset ? OffsetBalance(_offsetEscrowed, company, null) : Balance(_escrowed, company, product);

    public decimal Held(Company company, Product product) => Available(company, product) + Escrowed(company, product);

    /// <summary>Offsets the company can spend that were issued by one system.</summary>
    public decimal AvailableFrom(Company company, TradingSystem origin)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(origin);

        return OffsetBalance(_offsetAvailable, company, origin.Id);
    }

    /// <summary>Offsets the company can spend that were issued somewhere other than its own system.</summary>
    public decimal AvailableFromOthers(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return OffsetBalance(_offsetAvailable, company, null, except: company.System.Id);
    }

    /// <summary>Every offset the company holds, spent or set aside, issued by a system other than its own.</summary>
    public decimal HeldFromOthers(Company company) => AvailableFromOthers(company) + OffsetBalance(_offsetEscrowed, company, null, except: company.System.Id);

    /// <summary>Every offset the company holds, issued by one named system.</summary>
    public decimal HeldFrom(Company company, TradingSystem origin) => AvailableFrom(company, origin) + OffsetBalance(_offsetEscrowed, company, origin.Id);

    /// <summary>
    /// Hands every company the free allocation its units are due for a year, as allowances of
    /// that vintage, less anything it still owes the regulator from the previous year's
    /// shortfall. Each year can only be granted once.
    /// </summary>
    public void GrantFreeAllocation(int year)
    {
        if (!_simulation.Allocation.Years.Contains(year))
        {
            throw new ArgumentOutOfRangeException(
                nameof(year),
                year,
                $"This simulation runs for {_simulation.Allocation.Years.Count} years.");
        }

        if (!_grantedYears.Add(year))
        {
            throw new InvalidOperationException($"The free allocation for year {year} has already been granted.");
        }

        foreach (Company company in _simulation.Companies)
        {
            decimal entitlement = _simulation.Allocation.FreeAllocationFor(company, year)
                - _simulation.Compliance.PenaltyAllowanceDebitFor(company, year);

            if (entitlement > 0m)
            {
                Grant(company, Product.Allowance(year), entitlement);

                // The year's free allocation is the units' own: what each unit is due is allotted to
                // it, so a unit shows what it was given and can hand some to a sister unit. A penalty
                // debit is taken off the company's grant, so the units' shares are cut by the same
                // fraction rather than one unit paying for another's shortfall.
                decimal due = _simulation.Allocation.FreeAllocationFor(company, year);
                decimal share = due > 0m ? entitlement / due : 0m;

                AllotToUnits(company, Product.Allowance(year), unit => _simulation.Allocation.FreeAllocationFor(unit, year) * share);
            }

            decimal offsets = _simulation.Allocation.OffsetSupplyFor(company, year);

            if (offsets > 0m)
            {
                Grant(company, Product.Offset, offsets);
                AllotToUnits(company, Product.Offset, unit => _simulation.Allocation.OffsetSupplyFor(unit, year));
            }
        }
    }

    /// <summary>
    /// Splits what a company was just granted between its units, never above what the company still
    /// holds unallotted. A rounding remainder stays with the company rather than forcing one unit's
    /// share over the company's balance.
    /// </summary>
    private void AllotToUnits(Company company, Product product, Func<Unit, decimal> due)
    {
        foreach (Unit unit in company.Units)
        {
            decimal room = _simulation.Allotments.Unallotted(company, product);
            decimal share = due(unit);

            if (room > 0m && share > 0m)
            {
                _simulation.Allotments.Allot(unit, product, Math.Min(share, room));
            }
        }
    }

    /// <summary>Puts instruments into a company's hands; used for allocation, offsets and fines.</summary>
    public void Grant(Company company, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            AddOffset(_offsetAvailable, company, company.System.Id, volume);

            return;
        }

        Add(_available, company, product, volume);
    }

    /// <summary>
    /// Hands the company offsets that were issued in <paramref name="origin"/>, which may be another
    /// system: the administrator's "offsets from other systems" disbursal. The origin is what the
    /// company's own system measures against its <see cref="Parameters.OffsetsFromOtherSystemsLimit"/>.
    /// </summary>
    public void GrantOffsetsFrom(Company company, TradingSystem origin, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(origin);
        RequireVolume(volume);

        AddOffset(_offsetAvailable, company, origin.Id, volume);
    }

    /// <summary>Moves instruments between companies at once.</summary>
    public void Transfer(Company from, Company to, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            MoveOffsets(_offsetAvailable, from, to, volume);

            return;
        }

        Take(_available, from, product, volume);
        Add(_available, to, product, volume);
    }

    /// <summary>Takes instruments out of circulation for good: surrendered or forfeited.</summary>
    internal void Consume(Company company, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            TakeOffsets(_offsetAvailable, company, volume);

            return;
        }

        Take(_available, company, product, volume);
    }

    /// <summary>Sets instruments aside for a resting order or a trade offer.</summary>
    internal void Escrow(Company company, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            Dictionary<int, decimal> taken = TakeOffsets(_offsetAvailable, company, volume);

            foreach ((int origin, decimal amount) in taken)
            {
                AddOffset(_offsetEscrowed, company, origin, amount);
            }

            return;
        }

        Take(_available, company, product, volume);
        Add(_escrowed, company, product, volume);
    }

    /// <summary>Hands escrowed instruments back, for a cancelled order or a refused offer.</summary>
    internal void ReleaseEscrow(Company company, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            Dictionary<int, decimal> released = TakeOffsets(_offsetEscrowed, company, volume);

            foreach ((int origin, decimal amount) in released)
            {
                AddOffset(_offsetAvailable, company, origin, amount);
            }

            return;
        }

        Take(_escrowed, company, product, volume);
        Add(_available, company, product, volume);
    }

    /// <summary>Completes a trade: the seller's escrow becomes the buyer's holding.</summary>
    internal void SettleEscrow(Company seller, Company buyer, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(seller);
        ArgumentNullException.ThrowIfNull(buyer);
        RequireVolume(volume);

        if (product.IsOffset)
        {
            Dictionary<int, decimal> settled = TakeOffsets(_offsetEscrowed, seller, volume);

            // A tonne keeps its origin through a trade: what the seller got from another system is
            // still from that system in the buyer's hands.
            foreach ((int origin, decimal amount) in settled)
            {
                AddOffset(_offsetAvailable, buyer, origin, amount);
            }

            return;
        }

        Take(_escrowed, seller, product, volume);
        Add(_available, buyer, product, volume);
    }

    /// <summary>
    /// Takes only offsets from other systems, for the part of a surrender that counts against the
    /// cross-system share: the own pool is spent first everywhere else, so this never eats it.
    /// </summary>
    internal decimal ConsumeOffsetsFromOthers(Company company, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);

        if (volume <= 0m)
        {
            return 0m;
        }

        decimal taken = 0m;

        foreach (((int CompanyId, int OriginSystemId) key, decimal held) in _offsetAvailable.Where(entry => entry.Key.CompanyId == company.Id && entry.Key.OriginSystemId != company.System.Id).OrderBy(entry => entry.Key.OriginSystemId))
        {
            if (taken >= volume)
            {
                break;
            }

            decimal take = Math.Min(held, volume - taken);
            _offsetAvailable[(company.Id, key.OriginSystemId)] = held - take;
            taken += take;
        }

        return taken;
    }

    /// <summary>How much of a surrender came from offsets another system issued.</summary>
    internal decimal OthersPartOf(Company company, decimal volume) =>
        Math.Min(volume, HeldFromOthers(company));

    private static decimal Balance(
        Dictionary<(int CompanyId, Product Product), decimal> balances,
        Company company,
        Product product)
    {
        ArgumentNullException.ThrowIfNull(company);

        return balances.TryGetValue((company.Id, product), out decimal volume) ? volume : 0m;
    }

    /// <summary>The offsets a company holds, across one origin, across everything but one origin, or across all.</summary>
    private static decimal OffsetBalance(
        Dictionary<(int CompanyId, int OriginSystemId), decimal> balances,
        Company company,
        int? origin,
        int? except = null)
    {
        decimal total = 0m;

        foreach (((int companyId, int originId), decimal volume) in balances)
        {
            if (companyId != company.Id)
            {
                continue;
            }

            if (origin is { } wanted && originId != wanted)
            {
                continue;
            }

            if (except is { } skipped && originId == skipped)
            {
                continue;
            }

            total += volume;
        }

        return total;
    }

    /// <summary>
    /// Takes offsets out of one bucket, the company's own system first and then the other systems in
    /// id order, and reports what came from each origin. Assumption: a trade or a surrender spends the
    /// company's own offsets first, so the cross-system pool is kept for the year end and never leaves
    /// the company short of its own hold.
    /// </summary>
    private static Dictionary<int, decimal> TakeOffsets(
        Dictionary<(int CompanyId, int OriginSystemId), decimal> balances,
        Company company,
        decimal volume)
    {
        decimal held = OffsetBalance(balances, company, null);

        if (held < volume)
        {
            throw new InvalidOperationException(
                $"Company '{company.Name}' has insufficient offsets ({held} against {volume}).");
        }

        Dictionary<int, decimal> taken = [];
        decimal remaining = volume;
        List<int> origins = [company.System.Id, .. balances.Keys.Where(key => key.CompanyId == company.Id && key.OriginSystemId != company.System.Id).Select(key => key.OriginSystemId).Distinct().Order()];

        foreach (int origin in origins)
        {
            if (remaining <= 0m)
            {
                break;
            }

            decimal available = balances.GetValueOrDefault((company.Id, origin));
            decimal take = Math.Min(available, remaining);

            if (take <= 0m)
            {
                continue;
            }

            balances[(company.Id, origin)] = available - take;
            taken[origin] = take;
            remaining -= take;
        }

        return taken;
    }

    /// <summary>Moves offsets between two companies, keeping each tonne's origin.</summary>
    private static void MoveOffsets(
        Dictionary<(int CompanyId, int OriginSystemId), decimal> balances,
        Company from,
        Company to,
        decimal volume)
    {
        foreach ((int origin, decimal amount) in TakeOffsets(balances, from, volume))
        {
            balances[(to.Id, origin)] = balances.GetValueOrDefault((to.Id, origin)) + amount;
        }
    }

    private static void AddOffset(
        Dictionary<(int CompanyId, int OriginSystemId), decimal> balances,
        Company company,
        int origin,
        decimal volume) =>
        balances[(company.Id, origin)] = balances.GetValueOrDefault((company.Id, origin)) + volume;

    /// <summary>Reads a saved balance back into the bucket it belongs to, offsets by their origin.</summary>
    private void Store(
        LedgerBalanceSnapshot balance,
        Dictionary<(int CompanyId, Product Product), decimal> allowances,
        Dictionary<(int CompanyId, int OriginSystemId), decimal> offsets)
    {
        Product product = balance.Product.ToProduct();

        if (!product.IsOffset)
        {
            allowances[(balance.CompanyId, product)] = balance.Volume;

            return;
        }

        // A save from before offsets carried an origin is all the company's own supply.
        int origin = balance.OriginSystemId is > 0 and var saved
            ? saved
            : _simulation.FindCompany(balance.CompanyId).System.Id;

        offsets[(balance.CompanyId, origin)] = balance.Volume;
    }

    /// <summary>Offsets come out of the ledger with the system that issued them, as saved rows.</summary>
    private static IReadOnlyList<LedgerBalanceSnapshot> OffsetBalances(
        Dictionary<(int CompanyId, int OriginSystemId), decimal> balances)
    {
        return
        [
            .. balances
                .Select(entry => new LedgerBalanceSnapshot(
                    entry.Key.CompanyId,
                    new ProductSnapshot(ProductKind.Offset, 0),
                    entry.Value)
                {
                    OriginSystemId = entry.Key.OriginSystemId,
                })
                .OrderBy(row => row.CompanyId)
                .ThenBy(row => row.OriginSystemId),
        ];
    }

    /// <summary>
    /// Reads a bucket out in company, kind and vintage order, so a snapshot of the same state
    /// always comes out the same way round and rows can be compared or diffed.
    /// </summary>
    private static IReadOnlyList<LedgerBalanceSnapshot> Balances(
        Dictionary<(int CompanyId, Product Product), decimal> balances)
    {
        return
        [
            .. balances
                .Select(entry => new LedgerBalanceSnapshot(
                    entry.Key.CompanyId,
                    new ProductSnapshot(entry.Key.Product.Kind, entry.Key.Product.Vintage),
                    entry.Value))
                .OrderBy(row => row.CompanyId)
                .ThenBy(row => row.Product.Kind)
                .ThenBy(row => row.Product.Vintage),
        ];
    }

    private static void Add(
        Dictionary<(int CompanyId, Product Product), decimal> balances,
        Company company,
        Product product,
        decimal volume)
    {
        balances[(company.Id, product)] = Balance(balances, company, product) + volume;
    }

    private static void Take(
        Dictionary<(int CompanyId, Product Product), decimal> balances,
        Company company,
        Product product,
        decimal volume)
    {
        decimal held = Balance(balances, company, product);

        if (held < volume)
        {
            throw new InvalidOperationException(
                $"Company '{company.Name}' has insufficient {product} instruments ({held} against {volume}).");
        }

        balances[(company.Id, product)] = held - volume;
    }

    private static void RequireVolume(decimal volume)
    {
        if (volume <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "A volume must be greater than zero.");
        }
    }
}
