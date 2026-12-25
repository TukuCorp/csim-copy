using System.Reflection;
using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The console's separate functions each have a page and a place in the left menu, and the Controls
/// page keeps only what drives the clock and the markets.
/// </summary>
public sealed class ConsoleFunctionsTests : AdminScreenTestContext
{
    public ConsoleFunctionsTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
    }

    public static TheoryData<Type, string> Pages => new()
    {
        { typeof(AdminMessages), "messages" },
        { typeof(AdminFines), "fines" },
        { typeof(AdminOffsets), "offsets" },
        { typeof(AdminAbatement), "abatement" },
        { typeof(AdminShocks), "shocks" },
        { typeof(AdminModifications), "modifications" },
        { typeof(AdminAutoTrade), "auto-trade" },
    };

    [Theory]
    [MemberData(nameof(Pages))]
    public void Each_function_has_its_own_route_under_the_run(Type page, string segment)
    {
        page.GetCustomAttribute<RouteAttribute>()!.Template.Should().Be("/admin/run/{SimulationId:guid}/" + segment);
        page.GetCustomAttribute<LayoutAttribute>()!.LayoutType.Should().Be<AdminLayout>("only the console's layout refuses a non-administrator");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void The_menu_links_each_function(Type page, string segment)
    {
        _ = page;

        IRenderedComponent<AdminNav> nav = RenderComponent<AdminNav>(parameters => parameters.AddCascadingValue(Snapshot));

        nav.FindAll("a").Select(link => link.GetAttribute("href")).Should().Contain($"/admin/run/{SimulationId:D}/{segment}");
    }

    [Fact]
    public void The_modifications_page_gathers_the_changes_to_the_rules()
    {
        IRenderedComponent<AdminModifications> page = RenderComponent<AdminModifications>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#compliance-penalty").Should().NotBeNull();
        page.Find("#admin-future-modifications").Should().NotBeNull();
        page.Find("#rules-floor").Should().NotBeNull();
    }

    [Fact]
    public void A_page_opened_for_another_run_shows_the_hint_rather_than_its_form()
    {
        IRenderedComponent<AdminFines> page = RenderComponent<AdminFines>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, Guid.NewGuid()));

        page.FindAll("#fine-unit").Should().BeEmpty();
    }
}
