using System.Text.RegularExpressions;
using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// B3 (the method of allocation cannot be adjusted): the per-unit allocation factor is scenario
/// data, like baseline emissions, not an administrator control. The setup screen and every console
/// page must offer no editable control for a unit's allocation factor or the allocation method.
/// Assumption (reversible): if the owner later decides the console should expose it, delete this
/// test and bind DraftUnit.AllocationFactor in AdminSetup.
/// </summary>
public sealed class AllocationMethodPinTests : AdminScreenTestContext
{
    public AllocationMethodPinTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters { Years = 3 },
            Sectors = [new DraftSector { Name = "Power", EmissionShare = 1m }],
            Companies =
            [
                new DraftCompany
                {
                    Name = "Delta Power",
                    Sector = "Power",
                    OwnerKind = "human",
                    Capital = 1_000_000m,
                    Units =
                    [
                        new DraftUnit { Name = "Delta 1", BaselineEmissions = 100_000m, AllocationFactor = 0.9444m },
                        new DraftUnit { Name = "Delta 2", BaselineEmissions = 100_000m, AllocationFactor = 1.5m },
                    ],
                },
            ],
        };
        Session.ServerStatus = new ServerStatusView(
            true,
            "1.2.3",
            "Sqlite",
            null,
            0,
            0,
            [],
            new DateTimeOffset(2026, 11, 7, 8, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void No_console_page_offers_a_control_that_edits_a_unit_allocation_factor_or_method()
    {
        List<string> failures = [];

        Check("AdminSetup", RenderComponent<AdminSetup>().Markup, failures);
        Check("AdminRuns", RenderComponent<AdminRuns>(p => p.AddCascadingValue(Snapshot)).Markup, failures);
        Check("AdminServer", RenderComponent<AdminServer>(p => p.AddCascadingValue(Snapshot)).Markup, failures);
        Check("AdminRun", RenderFunction<AdminRun>(), failures);
        Check("AdminReports", RenderComponent<AdminReports>(p => p.AddCascadingValue(Snapshot).Add(component => component.SimulationId, SimulationId)).Markup, failures);
        Check("AdminSurrender", RenderComponent<AdminSurrender>(p => p.AddCascadingValue(Snapshot).Add(component => component.SimulationId, SimulationId)).Markup, failures);
        Check("AdminMarkets", RenderComponent<AdminMarkets>(p => p.AddCascadingValue(Snapshot).Add(component => component.SimulationId, SimulationId)).Markup, failures);
        Check("AdminCurrencies", RenderComponent<AdminCurrencies>(p => p.AddCascadingValue(Snapshot)).Markup, failures);
        // AdminTranslations is deliberately out of this scan: it is a generic editor of display
        // words for every resource key, so it trivially contains inputs named after the new labels.
        // It edits no scenario data and no ETS behaviour, which is what this pin is about.
        Check("AdminFines", RenderFunction<AdminFines>(), failures);
        Check("AdminAutoTrade", RenderFunction<AdminAutoTrade>(), failures);
        Check("AdminAbatement", RenderFunction<AdminAbatement>(), failures);
        Check("AdminMessages", RenderFunction<AdminMessages>(), failures);
        Check("AdminModifications", RenderFunction<AdminModifications>(), failures);
        Check("AdminOffsets", RenderFunction<AdminOffsets>(), failures);
        Check("AdminShocks", RenderFunction<AdminShocks>(), failures);

        string.Join(Environment.NewLine, failures).Should().BeEmpty(
            "the allocation factor is scenario fiction, not a console control (B3)");
    }

    private string RenderFunction<TPage>()
        where TPage : AdminFunctionPage =>
        RenderComponent<TPage>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId)).Markup;

    private static void Check(string page, string markup, List<string> failures)
    {
        foreach (Match match in Regex.Matches(markup, "<(input|select|textarea)\\b[^>]*>", RegexOptions.IgnoreCase))
        {
            string tag = match.Value;
            string key = (Attribute(tag, "id") + " " + Attribute(tag, "name")).ToLowerInvariant()
                .Replace("-", string.Empty)
                .Replace("_", string.Empty);

            if (key.Contains("allocationfactor", StringComparison.Ordinal)
                || key.Contains("allocationmethod", StringComparison.Ordinal))
            {
                failures.Add($"{page} offers an allocation editor: {tag}");
            }
        }
    }

    private static string Attribute(string tag, string name)
    {
        Match match = Regex.Match(tag, name + "\\s*=\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);

        return match.Success ? match.Groups[1].Value : string.Empty;
    }
}

/// <summary>
/// B3 on the player side: System info states the allocation method as fixed scenario text, in the
/// reader's language. There is nothing to adjust, so the screen says so instead of offering a control.
/// </summary>
public sealed class AllocationMethodDisplayTests : ScreenTestContext
{
    public AllocationMethodDisplayTests()
    {
        View = PlayerViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void System_info_states_the_allocation_method_as_fixed()
    {
        IRenderedComponent<SystemInfo> page = RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        page.Find("#system-allocation-method").TextContent.Should().Contain(
            Services.GetRequiredService<IStringLocalizer<SharedStrings>>()["AllocationMethodFixed"].Value);
    }

    [Fact]
    public void System_info_states_the_allocation_method_in_Vietnamese()
    {
        using CultureScope culture = new("vi-VN");
        _ = culture;

        IRenderedComponent<SystemInfo> page = RenderComponent<SystemInfo>(parameters => parameters
            .AddCascadingValue(Snapshot)
            .Add(component => component.SimulationId, SimulationId));

        string fixed_vi = Services.GetRequiredService<IStringLocalizer<SharedStrings>>()["AllocationMethodFixed"].Value;

        fixed_vi.Should().NotBe("Free allocation by historical emissions; set by the scenario");
        page.Find("#system-allocation-method").TextContent.Should().Contain(fixed_vi);
    }
}
