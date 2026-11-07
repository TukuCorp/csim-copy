using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Carbon intensity on the player dashboard (B12): where the player's sector sets an intensity
/// benchmark, the dashboard shows the company's actual intensity beside the target; otherwise
/// the card stays away.
/// </summary>
public sealed class DashboardIntensityTests : ScreenTestContext
{
    private const decimal Benchmark = 0.5m;

    private const decimal Output = 200_000m;

    public DashboardIntensityTests()
    {
        PlayerView sample = PlayerViewFixture.Sample(SimulationId);
        View = sample with
        {
            System = sample.System with
            {
                Sectors = [new SectorView("Power", 0.43m, 200, 137_000_000m) { IntensityBenchmark = Benchmark }],
            },
            Units =
            [
                new UnitView(1, "Delta Unit 1", "Power", 100_000m, 81_000m, 100_000m, 5_000m, 4_000_000m, false, false, 1, [])
                {
                    AnnualOutput = Output,
                },
            ],
        };
    }

    [Fact]
    public void A_benchmark_sector_shows_actual_intensity_beside_the_target()
    {
        IRenderedComponent<Dashboard> page = RenderComponent<Dashboard>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        // Forecast 100,000 t over an output of 200,000 against a target of 0.5 t per unit.
        page.Find("#carbon-intensity").TextContent.Should().Contain("0.50");
        page.Markup.Should().Contain("Carbon intensity");
        Charts.Options.Should().ContainSingle(option => option.Contains("gauge", StringComparison.Ordinal));
    }

    [Fact]
    public void Without_a_benchmark_there_is_no_intensity_card()
    {
        PlayerView sample = PlayerViewFixture.Sample(SimulationId);
        View = sample;

        IRenderedComponent<Dashboard> page = RenderComponent<Dashboard>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.FindAll("#carbon-intensity").Should().BeEmpty();
    }
}
