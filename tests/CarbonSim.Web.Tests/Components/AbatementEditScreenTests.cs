using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The Controls page's Add Abatement and Edit Abatement during a run (catalog `AddNewSectorAbatement`,
/// `EditAbatement`): a sector's project chosen, its terms shown to change, or a new one typed in.
/// </summary>
public sealed class AbatementEditScreenTests : AdminScreenTestContext
{
    public AbatementEditScreenTests()
    {
        AdminSnapshot sample = AdminViewFixture.Sample(SimulationId);
        Snapshot = sample with
        {
            Run = sample.Run! with
            {
                Sectors =
                [
                    new AdminSectorView("Power", 1m, 2, 900_000m)
                    {
                        AbatementMenu = [new AbatementMenu("P1", "Boiler efficiency", 0.05m, 100m, -2m, 1m, 10)],
                    },
                ],
            },
        };
    }

    [Fact]
    public void Choosing_a_sector_project_fills_its_terms_and_saving_sends_the_edit()
    {
        IRenderedComponent<AdminAbatement> page = Render();

        page.Find("#edit-abatement-option").Change("P1");

        page.Find("#edit-abatement-name").GetAttribute("value").Should().Be("Boiler efficiency");
        page.Find("#edit-abatement-reduction").GetAttribute("value").Should().Be("5");

        page.Find("#edit-abatement-upfront").Change("150");
        page.Find("#admin-save-abatement").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("set-abatement:Power:P1:Boiler efficiency:0.05:150:-2:1:10");
    }

    [Fact]
    public void A_new_project_is_typed_in_and_sent_under_its_own_code()
    {
        IRenderedComponent<AdminAbatement> page = Render();

        page.Find("#edit-abatement-option").Change(string.Empty);
        page.Find("#edit-abatement-code").Change("P9");
        page.Find("#edit-abatement-name").Change("Fuel switch");
        page.Find("#edit-abatement-reduction").Change("8");
        page.Find("#edit-abatement-upfront").Change("60");
        page.Find("#edit-abatement-revenue").Change("0");
        page.Find("#edit-abatement-implementation").Change("1");
        page.Find("#edit-abatement-lifetime").Change("6");
        page.Find("#admin-save-abatement").Click();

        Session.Actions.Should().ContainSingle().Which.Should().Be("set-abatement:Power:P9:Fuel switch:0.08:60:0:1:6");
    }

    [Fact]
    public void A_project_that_cannot_exist_is_refused_on_the_screen()
    {
        IRenderedComponent<AdminAbatement> page = Render();

        page.Find("#edit-abatement-option").Change(string.Empty);
        page.Find("#edit-abatement-code").Change("P9");
        page.Find("#admin-save-abatement").Click();

        Session.Actions.Should().BeEmpty();
        page.Find("#admin-abatement-edit .notice-error").Should().NotBeNull();
    }

    private IRenderedComponent<AdminAbatement> Render() => RenderComponent<AdminAbatement>(parameters => parameters
        .AddCascadingValue(Snapshot)
        .Add(component => component.SimulationId, SimulationId));
}
