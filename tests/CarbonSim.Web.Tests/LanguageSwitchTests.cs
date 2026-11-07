using Bunit;
using CarbonSim.Web.Components.Layout;
using CarbonSim.Web.Localization;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests;

/// <summary>
/// Admin #39's language half on the way out: a language the trainer adds to the console is one the
/// switch offers, written in its own words, without a restart.
/// </summary>
public sealed class LanguageSwitchTests : IDisposable
{
    private readonly string _file = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-i18n-tests",
        $"switch-{Guid.NewGuid():N}.json");

    [Fact]
    public void The_switch_lists_the_two_shipped_languages()
    {
        using TestContext context = Context();

        IRenderedComponent<LanguageSwitch> nav = context.RenderComponent<LanguageSwitch>();

        nav.FindAll("a").Select(link => link.GetAttribute("hreflang")).Should().Equal("en", "vi");
    }

    [Fact]
    public async Task A_language_added_on_the_console_appears_in_the_switch_under_its_own_name()
    {
        using TestContext context = Context();

        await context.Services.GetRequiredService<TranslationOverrideService>().AddLanguageAsync("th");

        IRenderedComponent<LanguageSwitch> nav = context.RenderComponent<LanguageSwitch>();

        var thai = nav.FindAll("a").Single(link => link.GetAttribute("hreflang") == "th");

        thai.TextContent.Should().Be(new System.Globalization.CultureInfo("th").NativeName);
        thai.GetAttribute("href").Should().Contain("culture=th");
    }

    private TestContext Context()
    {
        TestContext context = new();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLocalization();
        context.Services.AddSingleton(new TranslationOverrideService(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { TranslationOverridesFile = _file }));

        return context;
    }

    public void Dispose()
    {
        if (File.Exists(_file))
        {
            File.Delete(_file);
        }
    }
}
