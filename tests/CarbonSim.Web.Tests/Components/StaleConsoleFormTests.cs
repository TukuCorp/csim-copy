using AngleSharp.Dom;
using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Shared;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Console forms whose earlier choice stopped matching what is on the screen: a unit switched, a
/// company deleted, a year count changed, a growth band applied.
/// </summary>
public sealed class StaleConsoleFormTests : AdminScreenTestContext
{
    public StaleConsoleFormTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters { Years = 3, AnnualCapReductionRate = 0.03m },
            Sectors = [new DraftSector { Name = "Power" }],
            Companies = [new DraftCompany { Name = "Delta" }, new DraftCompany { Name = "Red River" }, new DraftCompany { Name = "Mekong" }],
        };
    }

    [Fact]
    public void A_project_chosen_for_one_unit_does_not_break_the_form_on_a_unit_with_fewer()
    {
        AdminRunDetail run = Snapshot.Run!;
        AdminUnitView first = run.Units[0];
        Snapshot = Snapshot with { Run = run with { Units = [first, run.Units[1] with { Opportunities = [first.Opportunities[0]] }] } };
        IRenderedComponent<AdminAbatement> page = RenderComponent<AdminAbatement>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#abatement-option").Change("1");
        page.Find("#abatement-unit").Change("2");
        page.Find("#abatement-option").Closest("section")!.QuerySelector("button")!.Click();

        Session.Actions.Should().ContainSingle().Which.Should().StartWith("abatement:2:0");
    }

    [Fact]
    public void A_growth_band_that_was_applied_is_the_one_the_next_change_starts_from()
    {
        Snapshot = Snapshot with { Run = Snapshot.Run! with { FutureYears = [new AdminFutureYearView(2, 950_000m, 0.9m, 855_000m, 95_000m, 0m)] } };
        IRenderedComponent<CascadingValue<AdminSnapshot>> page = RenderComponent<CascadingValue<AdminSnapshot>>(parameters => parameters
            .Add(cascade => cascade.Value, Snapshot)
            .AddChildContent<AdminModifications>(child => child.Add(component => component.SimulationId, SimulationId)));
        AdminRunDetail run = Snapshot.Run!;
        AdminGrowthView changed = run.Parameters.BausGrowth[0] with { MinAnnualRate = 0.11m, MaxAnnualRate = 0.12m };

        page.Find("#future-growth-0-min").GetAttribute("placeholder").Should().NotBe(Display.Percent(0.11m));

        // The cascade drops its child content whenever its parameters are set, so the page is handed over again.
        page.SetParametersAndRender(parameters => parameters
            .Add(
                cascade => cascade.Value,
                Snapshot with { Run = run with { Parameters = run.Parameters with { BausGrowth = [changed, .. run.Parameters.BausGrowth.Skip(1)] } } })
            .AddChildContent<AdminModifications>(child => child.Add(component => component.SimulationId, SimulationId)));

        page.Find("#future-growth-0-min").GetAttribute("placeholder").Should().Be(Display.Percent(0.11m));
    }

    [Fact]
    public void A_reduction_target_still_holds_after_the_number_of_years_changes()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();
        page.Find("#setup-linear-cap").Change(true);
        page.Find("#setup-reduction-target").Change("20");
        Session.Draft!.Parameters.AnnualCapReductionRate.Should().Be(0.10m, "two steps of a tenth reach a fifth in three years");

        page.Find("#setup-years").Change("5");

        Session.Draft.Parameters.AnnualCapReductionRate.Should().Be(0.05m, "four steps reach the same fifth in five years");
    }

    [Fact]
    public void A_new_unit_goes_to_the_company_chosen_even_after_another_was_deleted()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();
        page.Find("#setup-new-unit-company").Change("2");
        page.Find("#setup-company-0-delete").Click();

        page.Find("#setup-new-unit-name").Change("Mekong 1");
        page.Find("#setup-add-unit").Click();

        Session.Draft!.Companies.Single(company => company.Name == "Mekong").Units.Should().ContainSingle();
    }

    [Fact]
    public void An_uploaded_scenario_that_names_no_currency_plays_in_the_hosts_as_an_opened_one_does()
    {
        using IDisposable currency = Display.UseCurrency(new CurrencyDisplay(CurrencyDisplay.Vnd, 25_000m));
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(
            File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json")),
            "vietnam-2024.json"));

        page.Find("#setup-currency-code").GetAttribute("value").Should().Be(CurrencyDisplay.Vnd);
    }
}
