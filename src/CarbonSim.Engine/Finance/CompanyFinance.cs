using CarbonSim.Engine.Abatement;
using CarbonSim.Engine.Domain;

namespace CarbonSim.Engine.Finance;

/// <summary>
/// The company's books. Operating profit comes from its units, abatement adds or subtracts its
/// running revenue, trading and compliance move money through <see cref="CashLedger"/>, and a
/// company that ends a year in the red pays interest on the balance it is carrying.
/// </summary>
public sealed class CompanyFinance
{
    private readonly ISystemScope _simulation;

    public CompanyFinance(ISystemScope simulation)
    {
        ArgumentNullException.ThrowIfNull(simulation);

        _simulation = simulation;
    }

    /// <summary>How much of the credit line is left; it shrinks once the company is in the red.</summary>
    public decimal AvailableOverdraft(Company company)
    {
        ArgumentNullException.ThrowIfNull(company);

        decimal headroom = _simulation.Cash.CreditLimit(company) + Math.Min(company.Capital, 0m);

        return headroom < 0m ? 0m : headroom;
    }

    /// <summary>
    /// What the company's units earn in a year before abatement and compliance. A unit shut down for
    /// the year does not run, so it earns nothing that year.
    /// </summary>
    public decimal NormalOperatingProfit(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireYear(year);

        return company.Units
            .Where(unit => !_simulation.Abatements.IsShutDown(unit, year))
            .Sum(unit => unit.NormalOperatingProfit);
    }

    /// <summary>What abatement projects pay or cost the company in a year, once they are operating.</summary>
    public decimal AbatementNetRevenue(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireYear(year);

        return company.Units
            .SelectMany(unit => _simulation.Abatements.For(unit))
            .Sum(project => project.OperatingRevenueIn(year));
    }

    /// <summary>Operating profit with the abatement result folded in.</summary>
    public decimal NopWithAbatement(Company company, int year) =>
        NormalOperatingProfit(company, year) + AbatementNetRevenue(company, year);

    /// <summary>Everything that happened to the company's cash in a year.</summary>
    public decimal NetRevenue(Company company, int year) => _simulation.Cash.MovementsFor(company, year);

    /// <summary>Interest charged on a negative balance in a year, as a negative amount.</summary>
    public decimal Interest(Company company, int year) =>
        _simulation.Cash.MovementsFor(company, year, CashCategory.Interest);

    /// <summary>
    /// The company's year from the cash ledger, line by line. Every movement is stamped with the year it
    /// happened in, so the capital a year opened with is today's capital less everything since.
    /// </summary>
    public CompanyYearReport YearReport(Company company, int year)
    {
        ArgumentNullException.ThrowIfNull(company);
        RequireYear(year);

        CashLedger cash = _simulation.Cash;
        decimal sinceStart = cash.Movements
            .Where(movement => ReferenceEquals(movement.Company, company) && movement.Year >= year)
            .Sum(movement => movement.Amount);
        decimal start = company.Capital - sinceStart;

        return new CompanyYearReport(
            year,
            start,
            cash.MovementsFor(company, year, CashCategory.OperatingProfit),
            cash.MovementsFor(company, year, CashCategory.AbatementNetRevenue),
            cash.MovementsFor(company, year, CashCategory.AbatementCapital),
            cash.MovementsFor(company, year, CashCategory.AuctionPurchase),
            cash.MovementsFor(company, year, CashCategory.SecondaryPurchase, CashCategory.OtcPurchase),
            cash.MovementsFor(company, year, CashCategory.InstrumentSale),
            cash.MovementsFor(company, year, CashCategory.Penalty),
            cash.MovementsFor(company, year, CashCategory.Fine),
            cash.MovementsFor(company, year, CashCategory.Interest),
            start + cash.MovementsFor(company, year));
    }

    /// <summary>
    /// Closes the books on a year: interest first, on the balance the company is carrying, then
    /// the year's operating profit and abatement result are paid in. Charging interest first
    /// means a good year cannot erase what borrowing cost.
    /// </summary>
    public void CloseYear(int year)
    {
        RequireYear(year);

        Parameters parameters = _simulation.Rules;

        foreach (Company company in _simulation.Companies)
        {
            // An unlimited budget locks the interest rate at zero (catalog `UnlimitedBudget`).
            if (company.Capital < 0m && parameters.OverdraftInterestRate > 0m && !parameters.UnlimitedBudget)
            {
                decimal interest = -Math.Round(-company.Capital * parameters.OverdraftInterestRate, 2, MidpointRounding.AwayFromZero);
                _simulation.Cash.Charge(company, -interest, CashCategory.Interest, $"Interest on borrowing in year {year}");
            }

            decimal operatingProfit = NormalOperatingProfit(company, year);

            if (operatingProfit > 0m)
            {
                _simulation.Cash.Deposit(company, operatingProfit, CashCategory.OperatingProfit, $"Normal operating profit, year {year}");
            }

            decimal abatementRevenue = AbatementNetRevenue(company, year);

            if (abatementRevenue > 0m)
            {
                _simulation.Cash.Deposit(company, abatementRevenue, CashCategory.AbatementNetRevenue, $"Abatement net revenue, year {year}");
            }
            else if (abatementRevenue < 0m)
            {
                _simulation.Cash.Charge(company, -abatementRevenue, CashCategory.AbatementNetRevenue, $"Abatement net cost, year {year}");
            }
        }
    }

    private void RequireYear(int year)
    {
        if (year < 1 || year > _simulation.Allocation.Years.Count)
        {
            throw new ArgumentOutOfRangeException(
                nameof(year),
                year,
                $"This simulation runs for {_simulation.Allocation.Years.Count} years.");
        }
    }
}
