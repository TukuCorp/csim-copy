using CarbonSim.Engine.Finance;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Tests.Components;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The console company profit-and-loss export: one row per company and year with every line the
/// on-screen report shows, so the debrief spreadsheet and the screen never disagree.
/// </summary>
public sealed class AdminCompanyReportsCsvTests
{
    private static readonly Guid SimulationId = Guid.NewGuid();

    [Fact]
    public void The_company_reports_export_lists_every_companys_years()
    {
        AdminRunDetail detail = AdminViewFixture.Detail(SimulationId, "YearEnded") with
        {
            CompanyReports =
            [
                new AdminCompanyReportView(
                    "Delta Power",
                    [new CompanyYearReport(1, 1_000_000m, 400_000m, -10_000m, -50_000m, -100_000m, -25_000m, 30_000m, 0m, -7_000m, 0m, 1_238_000m)]),
            ],
        };

        string? csv = AdminCsv.For(AdminReport.CompanyReports, detail);

        csv.Should().NotBeNull("the profit-and-loss report is exported like the other console reports");
        csv.Should().Contain("Delta Power").And.Contain("1238000");
    }
}


