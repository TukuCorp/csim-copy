using System.Reflection;
using Bunit;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace CarbonSim.Web.Tests.Components;

/// <summary>Where the server page sits in the console, and the two guards it carries.</summary>
public sealed class ServerScreenTests : AdminScreenTestContext
{
    [Fact]
    public void The_server_page_asks_for_the_administrator_policy_and_the_console_layout()
    {
        typeof(AdminServer).GetCustomAttribute<RouteAttribute>()!.Template.Should().Be("/admin/server");
        typeof(AdminServer).GetCustomAttribute<LayoutAttribute>()!.LayoutType.Should().Be<AdminLayout>(
            "the console layout refuses a non-administrator who arrives by in-app navigation");
        typeof(AdminServer).GetCustomAttribute<AuthorizeAttribute>()!.Policy.Should().Be(HostAuthorization.AdministratorPolicy);
    }

    [Fact]
    public void The_menu_links_the_server_page_with_or_without_a_run_open()
    {
        IRenderedComponent<AdminNav> nav = RenderComponent<AdminNav>(parameters => parameters.AddCascadingValue(Snapshot));

        nav.FindAll("a").Select(link => link.GetAttribute("href")).Should().Contain("/admin/server");
    }
}
