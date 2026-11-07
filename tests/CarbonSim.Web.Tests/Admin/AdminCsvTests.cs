using CarbonSim.Web.Admin;
using CarbonSim.Web.Tests.Components;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Admin;

/// <summary>
/// The system CSV carries the same rows the player and console report screens read, so an
/// exported file and the table it sits beside never disagree about what the room has done.
/// </summary>
public sealed class AdminCsvTests
{
    [Fact]
    public void The_system_csv_carries_the_rows_the_report_screens_read()
    {
        AdminRunDetail detail = AdminViewFixture.Detail(Guid.NewGuid(), "Running") with
        {
            ReserveWithheldThisYear = 10_000m,
            ReserveWithheldToDate = 10_000m,
        };

        string? csv = AdminCsv.For("system", detail);

        csv.Should().NotBeNull();
        csv.Should().Contain("Government reserve withheld");
        csv.Should().Contain("Secondary market");
        csv.Should().Contain("Average auction price");
        csv.Should().Contain("Abatement undertaken");
    }
}
