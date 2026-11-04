using System.Globalization;
using CarbonSim.Engine.Reporting;
using CarbonSim.Web.Resources;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Components.Shared;

/// <summary>One line of the system report: what it measures, this year and to date.</summary>
public sealed record SystemReportRow(string Label, string ThisYear, string ToDate);

/// <summary>
/// The system report's rows, in the original's order and on its figures: allowances sold by the
/// government and in the secondary market apart, abatement undertaken in tonnes, and the number and
/// value of penalties as two lines. The player's System info and the trainer's Reports read the same
/// rows, so the two screens cannot disagree about what the room has done.
/// </summary>
public static class SystemReportRows
{
    /// <param name="currency">The run's currency, which the money lines are written in.</param>
    /// <param name="totalOffsetsAvailable">The offsets the scenario hands out over the whole run, one figure shown under To date.</param>
    public static IReadOnlyList<SystemReportRow> For(IStringLocalizer<SharedStrings> strings, CurrencyDisplay currency, SystemTotals now, SystemTotals all, decimal totalOffsetsAvailable)
    {
        ArgumentNullException.ThrowIfNull(strings);
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentNullException.ThrowIfNull(now);
        ArgumentNullException.ThrowIfNull(all);

        return
        [
            Tonnes(strings["Cap"], now.Cap, all.Cap),
            Tonnes(strings["FreeAllowancesThisYear"], now.FreeAllocation, all.FreeAllocation),
            Tonnes(strings["TotalAllowancesOnOffer"], now.AuctionableVolume, all.AuctionableVolume),
            Tonnes(strings["ForecastEmissionsForAllEconomicSectors"], now.BusinessAsUsualEmissions, all.BusinessAsUsualEmissions),
            Tonnes(strings["DifferenceBetweenForecastEmissionsAndEmissionsReduced"], now.ForecastEmissions, all.ForecastEmissions),
            Tonnes(strings["AllowancesSurrenderedToGovernment"], now.AllowancesSurrendered, all.AllowancesSurrendered),
            Tonnes(strings["OffsetsIssued"], now.OffsetsIssued, all.OffsetsIssued),
            new(strings["TotalOffsetsAvailable"], string.Empty, Display.Tonnes(totalOffsetsAvailable)),
            Tonnes(strings["OffsetsSurrenderedToGovernment"], now.OffsetsSurrendered, all.OffsetsSurrendered),
            Tonnes(strings["AllowancesBankedForTheNextYear"], now.Banked, all.Banked),
            Tonnes(strings["Forfeited"], now.Forfeited, all.Forfeited),
            Tonnes(strings["AllowancesSoldByGovernment"], now.AuctionVolume, all.AuctionVolume),
            Tonnes(strings["AllowancesSoldInSecondaryMarket"], now.AllowancesSold, all.AllowancesSold),
            new(strings["AuctionRevenueCollectedByGovernment"], currency.Money(now.AuctionRevenue), currency.Money(all.AuctionRevenue)),
            new(strings["AverageAllowancePriceAllChannels"], currency.Price(now.AverageAllowancePrice), currency.Price(all.AverageAllowancePrice)),
            new(strings["AuctionAveragePrice"], currency.Price(now.AuctionAveragePrice), currency.Price(all.AuctionAveragePrice)),
            new(strings["Average"] + " " + strings["Offset"], currency.Price(now.AverageOffsetPrice), currency.Price(all.AverageOffsetPrice)),
            Tonnes(strings["AbatementUndertaken"], now.AbatementTonnes, all.AbatementTonnes),
            Tonnes(strings["EmissionReductions"], now.EmissionsReduced, all.EmissionsReduced),
            new(
                strings["NumberOfCompliancePenaltiesApplied"],
                now.PenaltyCount.ToString(CultureInfo.CurrentCulture),
                all.PenaltyCount.ToString(CultureInfo.CurrentCulture)),
            new(strings["ValueOfGovtPenaltiesApplied"], currency.Money(now.PenaltyValue), currency.Money(all.PenaltyValue)),
        ];
    }

    private static SystemReportRow Tonnes(string label, decimal thisYear, decimal toDate) =>
        new(label, Display.Tonnes(thisYear), Display.Tonnes(toDate));
}
