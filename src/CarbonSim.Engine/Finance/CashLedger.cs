using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Snapshot;

namespace CarbonSim.Engine.Finance;

/// <summary>
/// Every movement of money in the simulation, in one place. Spending is refused when it would
/// take a company past its credit limit; money set aside for an order or a bid is marked
/// unavailable until the order is cancelled or the trade settles, which is what makes
/// "cannot spend what you have already promised" true rather than merely documented.
/// </summary>
public sealed class CashLedger
{
    private readonly ISystemScope _simulation;
    private readonly List<CashMovement> _movements = [];

    internal CashLedger(ISystemScope simulation)
    {
        _simulation = simulation;
    }

    public IReadOnlyList<CashMovement> Movements => _movements;

    /// <summary>
    /// Puts back every movement in the order and with the sequence numbers it was recorded
    /// under. Later movements carry on from there, so a restored run's ledger reads as one
    /// uninterrupted history. Company balances are put back with the companies themselves, by
    /// <see cref="Domain.Company.Restore"/>.
    /// </summary>
    internal void Restore(CashLedgerSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        _movements.Clear();

        foreach (CashMovementSnapshot movement in snapshot.Movements)
        {
            _movements.Add(new CashMovement(
                movement.Sequence,
                movement.Year,
                _simulation.FindCompany(movement.CompanyId),
                movement.Category,
                movement.Amount,
                movement.Description));
        }
    }

    /// <summary>Money the company could spend right now.</summary>
    public decimal Available(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return company.Capital - company.EscrowedCash;
    }

    public decimal Escrowed(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return company.EscrowedCash;
    }

    /// <summary>
    /// A credit line no exercise reaches: what an unlimited budget lends. A figure rather than no limit
    /// at all, so every sum a screen or a bot does with the limit stays an ordinary decimal.
    /// </summary>
    public const decimal UnlimitedCredit = 1_000_000_000_000_000m;

    /// <summary>The most the company may be overdrawn by: its own limit, or no practical limit under an unlimited budget.</summary>
    public decimal CreditLimit(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        return _simulation.Rules.UnlimitedBudget ? UnlimitedCredit : company.OverdraftLimit;
    }

    /// <summary>True when the company could pay this without breaking its credit limit.</summary>
    public bool CanAfford(Company company, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(company);

        return Available(company) - amount >= -CreditLimit(company);
    }

    /// <summary>Money in, from any source.</summary>
    public void Deposit(Company company, decimal amount, CashCategory category, string description)
    {
        RequireMovement(company, amount, description);

        company.AdjustCapital(amount);
        Record(company, category, amount, description);
    }

    /// <summary>Money out, refused if it would take the company past its credit limit.</summary>
    public void Withdraw(Company company, decimal amount, CashCategory category, string description)
    {
        RequireMovement(company, amount, description);

        if (!CanAfford(company, amount))
        {
            throw new InvalidOperationException(
                $"Company '{company.Name}' cannot pay {amount}: it would go past its credit limit "
                + $"({Available(company)} available against a limit of {CreditLimit(company)}).");
        }

        company.AdjustCapital(-amount);
        Record(company, category, -amount, description);
    }

    /// <summary>
    /// Money out that nobody may refuse: a penalty or a fine. The regulator does not extend
    /// credit, so this is the one movement that can take a company past its limit.
    /// </summary>
    public void Charge(Company company, decimal amount, CashCategory category, string description)
    {
        RequireMovement(company, amount, description);

        company.AdjustCapital(-amount);
        Record(company, category, -amount, description);
    }

    /// <summary>Sets money aside for an order or a bid, so it cannot be spent twice.</summary>
    public void Escrow(Company company, decimal amount)
    {
        RequireMovement(company, amount, "escrow");

        if (!CanAfford(company, amount))
        {
            throw new InvalidOperationException(
                $"Company '{company.Name}' cannot set aside {amount}: it would go past its credit limit "
                + $"({Available(company)} available against a limit of {CreditLimit(company)}).");
        }

        company.AdjustEscrow(amount);
    }

    /// <summary>Hands set-aside money back when an order is cancelled or a bid loses.</summary>
    public void ReleaseEscrow(Company company, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(company);

        if (amount <= 0m)
        {
            return;
        }

        company.AdjustEscrow(-amount);
    }

    /// <summary>Completes a purchase: the buyer's set-aside money becomes the seller's.</summary>
    public void SettleEscrow(Company buyer, Company seller, decimal amount, CashCategory category, string description)
    {
        ArgumentNullException.ThrowIfNull(buyer);
        ArgumentNullException.ThrowIfNull(seller);

        if (amount <= 0m)
        {
            return;
        }

        if (buyer.EscrowedCash < amount)
        {
            throw new InvalidOperationException(
                $"Company '{buyer.Name}' has only {buyer.EscrowedCash} set aside, which does not cover {amount}.");
        }

        buyer.AdjustEscrow(-amount);
        buyer.AdjustCapital(-amount);
        seller.AdjustCapital(amount);

        Record(buyer, category, -amount, description);
        Record(seller, CashCategory.InstrumentSale, amount, description);
    }

    /// <summary>
    /// Completes a purchase where the money leaves the companies: auction revenue goes to the
    /// government, which keeps its own account rather than a company's books.
    /// </summary>
    public void SettleEscrow(Company buyer, decimal amount, CashCategory category, string description)
    {
        ArgumentNullException.ThrowIfNull(buyer);

        if (amount <= 0m)
        {
            return;
        }

        if (buyer.EscrowedCash < amount)
        {
            throw new InvalidOperationException(
                $"Company '{buyer.Name}' has only {buyer.EscrowedCash} set aside, which does not cover {amount}.");
        }

        buyer.AdjustEscrow(-amount);
        buyer.AdjustCapital(-amount);

        Record(buyer, category, -amount, description);
    }

    /// <summary>What a company's money did in one year: money in less money out.</summary>
    public decimal MovementsFor(Company company, int year, params CashCategory[] categories)
    {
        ArgumentNullException.ThrowIfNull(company);

        return _movements
            .Where(movement => ReferenceEquals(movement.Company, company) && movement.Year == year)
            .Where(movement => categories.Length == 0 || categories.Contains(movement.Category))
            .Sum(movement => movement.Amount);
    }

    private void Record(Company company, CashCategory category, decimal amount, string description)
    {
        _movements.Add(new CashMovement(_movements.Count + 1, _simulation.CurrentYear, company, category, amount, description));
    }

    private static void RequireMovement(Company company, decimal amount, string description)
    {
        ArgumentNullException.ThrowIfNull(company);

        if (amount <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "A money movement must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new ArgumentException("A money movement needs a description.", nameof(description));
        }
    }
}
