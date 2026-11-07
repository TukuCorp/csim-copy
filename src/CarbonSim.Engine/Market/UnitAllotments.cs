using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Market;

/// <summary>One unit's share of what its company holds of one product.</summary>
public sealed record UnitAllotment(Unit Unit, Product Product, decimal Volume);

/// <summary>
/// How much of what a company holds each of its units has been allotted. The engine keeps
/// instruments at company level - the ledger, compliance, the auction and the exchange all count a
/// company's balances - so a unit does not own a separate pile; what it has is a share of its own
/// company's pile, and the year's free allocation is allotted to the unit it is due on.
/// </summary>
/// <remarks>
/// A transfer re-splits that share between two units of one company and moves nothing out of the
/// company, so a company's balances, its compliance figures and the seeded run are where they were.
/// What the split decides is which unit the year end draws its surrender out of, which is what a
/// unit's own holdings show afterwards. Assumption: the original's Company Management moves funds
/// and instruments between a company's units (catalog <c>TransferFrom</c>, <c>TransferTo</c>,
/// <c>CompanyTransferAllowancesSuccessful</c>); the clone keeps compliance at company level, so the
/// smallest change that fits is the per-unit allotment the surrender is drawn against. Tonnage a
/// company buys or is granted outside a year's allocation stays unallotted and covers whichever of
/// its units needs it.
/// </remarks>
public sealed class UnitAllotments
{
    private readonly ISystemScope _simulation;
    private readonly Dictionary<(int UnitId, Product Product), decimal> _allotted = [];

    internal UnitAllotments(ISystemScope simulation)
    {
        _simulation = simulation;
    }

    /// <summary>What one unit has been allotted of one product.</summary>
    public decimal Allotted(Unit unit, Product product)
    {
        ArgumentNullException.ThrowIfNull(unit);

        return _allotted.TryGetValue((unit.Id, product), out decimal volume) ? volume : 0m;
    }

    /// <summary>What the company has allotted across all of its units of one product.</summary>
    public decimal Allotted(Company company, Product product)
    {
        ArgumentNullException.ThrowIfNull(company);

        return company.Units.Sum(unit => Allotted(unit, product));
    }

    /// <summary>Every allotment the company's units hold, in unit and product order, for a screen.</summary>
    public IReadOnlyList<UnitAllotment> For(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        List<UnitAllotment> rows = [];

        foreach (Product product in HeldProducts(company))
        {
            foreach (Unit unit in company.Units)
            {
                decimal volume = Allotted(unit, product);

                if (volume > 0m)
                {
                    rows.Add(new UnitAllotment(unit, product, volume));
                }
            }
        }

        return rows;
    }

    /// <summary>What the company holds of one product that no unit has been allotted yet.</summary>
    public decimal Unallotted(Company company, Product product)
    {
        ArgumentNullException.ThrowIfNull(company);

        return _simulation.Ledger.Available(company, product) - Allotted(company, product);
    }

    /// <summary>
    /// Allots part of what the company holds to one of its units. Never more than the company still
    /// has unallotted, so the units can never promise more than the company owns.
    /// </summary>
    internal void Allot(Unit unit, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(unit);

        if (volume <= 0m)
        {
            return;
        }

        decimal room = Unallotted(unit.Company, product);

        if (room < volume)
        {
            throw new InvalidOperationException(
                $"'{unit.Company.Name}' holds {room} unallotted {product}, so {volume} cannot be allotted to '{unit.Name}'.");
        }

        _allotted[(unit.Id, product)] = Allotted(unit, product) + volume;
    }

    /// <summary>Moves an allotment from one unit to another; the company's own balances do not move.</summary>
    internal void Move(Unit from, Unit to, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);

        decimal held = Allotted(from, product);

        if (volume <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(volume), volume, "A transfer must move more than nothing.");
        }

        if (volume > held)
        {
            throw new InvalidOperationException(
                $"'{from.Name}' holds only {held} {product}, so {volume} cannot be transferred out of it.");
        }

        _allotted[(from.Id, product)] = held - volume;
        _allotted[(to.Id, product)] = Allotted(to, product) + volume;
    }

    /// <summary>
    /// Takes a company's own surrender out of its units: the tonnage comes off the units in the
    /// company's order, as far as they hold any, and the rest comes off the unallotted balance. The
    /// ledger has already taken the tonnage; this only says which unit's share it came from, so the
    /// amounts the year end reports never depend on the split.
    /// </summary>
    internal void DrawDown(Company company, Product product, decimal volume)
    {
        ArgumentNullException.ThrowIfNull(company);

        decimal left = volume;

        foreach (Unit unit in company.Units)
        {
            if (left <= 0m)
            {
                break;
            }

            decimal held = Allotted(unit, product);
            decimal taken = Math.Min(held, left);

            if (taken > 0m)
            {
                _allotted[(unit.Id, product)] = held - taken;
                left -= taken;
            }
        }
    }

    /// <summary>Every allotment, in unit and product order, so a saved run keeps its split.</summary>
    internal UnitAllotmentsSnapshot ToSnapshot()
    {
        return new UnitAllotmentsSnapshot(
        [
            .. _allotted
                .Where(entry => entry.Value > 0m)
                .OrderBy(entry => entry.Key.UnitId)
                .ThenBy(entry => entry.Key.Product.Kind)
                .ThenBy(entry => entry.Key.Product.Vintage)
                .Select(entry => new UnitAllotmentSnapshot(
                    entry.Key.UnitId,
                    new ProductSnapshot(entry.Key.Product.Kind, entry.Key.Product.Vintage),
                    entry.Value)),
        ]);
    }

    /// <summary>Puts back the allotments a snapshot was taken with.</summary>
    internal void Restore(UnitAllotmentsSnapshot? snapshot)
    {
        _allotted.Clear();

        foreach (UnitAllotmentSnapshot row in snapshot?.Rows ?? (IReadOnlyList<UnitAllotmentSnapshot>)[])
        {
            _allotted[(_simulation.FindUnit(row.UnitId).Id, row.Product.ToProduct())] = row.Volume;
        }
    }

    /// <summary>The products this company's units have been allotted anything of.</summary>
    private IReadOnlyList<Product> HeldProducts(Company company)
    {
        return
        [
            .. _allotted
                .Where(entry => company.Units.Any(unit => unit.Id == entry.Key.UnitId) && entry.Value > 0m)
                .Select(entry => entry.Key.Product)
                .Distinct()
                .OrderBy(product => product.Kind)
                .ThenBy(product => product.Vintage),
        ];
    }
}
