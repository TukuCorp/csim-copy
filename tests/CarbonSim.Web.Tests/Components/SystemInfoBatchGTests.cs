using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Player;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// What System info says about the Batch G settings: a sector's intensity benchmark for this year and
/// how it moves, how many of a sector's companies the AI runs and at what difficulty, and the
/// exercise's own currency. An exercise that sets none of them shows what it always showed.
/// </summary>
public sealed class SystemInfoBatchGTests : ScreenTestContext
{
    private readonly CultureScope _culture = new("en-US");

    public SystemInfoBatchGTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void A_sector_with_a_benchmark_and_an_ai_share_says_so_in_the_sector_table()
    {
        SectorView power = View.System.Sectors[0] with
        {
            Settings = new SectorSettingsView(0.0213m, -0.03m, 0.5m, 30, 60, "Hard"),
        };
        View = View with { System = View.System with { Sectors = [power] } };

        string table = Render().Find("#system-sectors").TextContent;

        table.Should().Contain(Localizer(Services)["IntensityBenchmark"].Value);
        table.Should().Contain(Localizer(Services)["IntensityBenchmark_X_Y", "0.0213", "-3.0%"].Value);
        table.Should().Contain(Localizer(Services)["SectorAiCompanies_X_Y", 30, 60].Value);
        table.Should().Contain(Localizer(Services)["AiDifficultyHard"].Value);
    }

    [Fact]
    public void An_exercise_that_sets_none_of_them_shows_no_new_columns_or_lines()
    {
        IRenderedComponent<SystemInfo> page = Render();

        page.Find("#system-sectors").TextContent.Should().NotContain(Localizer(Services)["IntensityBenchmark"].Value)
            .And.NotContain(Localizer(Services)["SectorAiCompanies"].Value);
        page.Markup.Should().NotContain(Localizer(Services)["DisplayCurrency"].Value);
    }

    [Fact]
    public void An_exercise_currency_is_named_with_its_rate()
    {
        View = View with { Currency = CurrencyDisplay.For(ExerciseCurrencyScreenTests.Rules("VND", "₫", 25_000m), CurrencyDisplay.UsdDefault) };

        string markup = Render().Markup;

        markup.Should().Contain(Localizer(Services)["DisplayCurrency"].Value).And.Contain("VND (₫)");
        markup.Should().Contain(Localizer(Services)["ExchangeRate_X_Y", "25,000", "VND"].Value);
    }

    private IRenderedComponent<SystemInfo> Render() =>
        RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _culture.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>The console's run page lists the same settings among the run's parameters.</summary>
public sealed class AdminRunBatchGTests : AdminScreenTestContext
{
    [Fact]
    public void The_run_page_lists_each_sectors_benchmark_and_ai_and_the_exercise_currency()
    {
        using CultureScope culture = new("en-US");
        AdminSnapshot snapshot = AdminViewFixture.Sample(SimulationId);
        AdminRunDetail run = snapshot.Run!;
        run = run with
        {
            Sectors = [run.Sectors[0] with { Settings = new SectorSettingsView(0.0213m, -0.03m, 0.5m, 1, 2, null) }],
            Currency = CurrencyDisplay.For(ExerciseCurrencyScreenTests.Rules("EUR", "€", 1m), CurrencyDisplay.UsdDefault),
        };
        Snapshot = snapshot with { Run = run };

        string text = RenderComponent<AdminRun>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId)).Find("#admin-parameters").TextContent;

        text.Should().Contain(Localizer(Services)["AdminSectorIntensity_X", "Power"].Value);
        text.Should().Contain(Localizer(Services)["IntensityBenchmark_X_Y", "0.0213", "-3.0%"].Value);
        text.Should().Contain(Localizer(Services)["AdminSectorAi_X", "Power"].Value);
        text.Should().Contain(Localizer(Services)["SectorAiCompanies_X_Y", 1, 2].Value);
        text.Should().Contain("EUR (€)");
    }

    [Fact]
    public void A_run_without_them_lists_none()
    {
        string text = RenderComponent<AdminRun>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId)).Find("#admin-parameters").TextContent;

        text.Should().NotContain(Localizer(Services)["AdminSectorIntensity_X", "Power"].Value);
        text.Should().NotContain(Localizer(Services)["AdminSectorAi_X", "Power"].Value);
        text.Should().NotContain(Localizer(Services)["DisplayCurrency"].Value);
    }

    public AdminRunBatchGTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
    }

    private static Microsoft.Extensions.Localization.IStringLocalizer<CarbonSim.Web.Resources.SharedStrings> Localizer(IServiceProvider services) =>
        Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<Microsoft.Extensions.Localization.IStringLocalizer<CarbonSim.Web.Resources.SharedStrings>>(services);
}
