using Bunit;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Localization;
using CarbonSim.Web.Resources;
using CarbonSim.Web.Tests;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Admin #39: the console page that lists every resource key with its English and Vietnamese
/// values and lets the trainer override a value for this host, and the player glossary of the
/// domain vocabulary in both languages.
/// </summary>
public sealed class TranslationPageTests : TestContext
{
    private readonly string _file = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-i18n-tests",
        $"page-{Guid.NewGuid():N}.json");

    public TranslationPageTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();
        TranslationOverrideService overrides = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { TranslationOverridesFile = _file });
        Services.AddSingleton(overrides);
        Services.AddSingleton(new GlossaryService(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { GlossaryFile = _glossaryFile },
            overrides));
    }

    private readonly string _glossaryFile = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-i18n-tests",
        $"glossary-{Guid.NewGuid():N}.json");

    [Fact]
    public void The_translations_page_lists_every_key_with_both_languages()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translations-table").Should().NotBeNull();
        page.Markup.Should().Contain("Dashboard");
        page.Markup.Should().Contain(Localizer(Services)["Dashboard"].Value);
        page.Markup.Should().Contain("B\u1ea3ng \u0111i\u1ec1u khi\u1ec3n");
    }

    [Fact]
    public void Saving_an_override_stores_it_for_this_host()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translate-vi-Dashboard").Change("B\u1ea3ng tùy ch\u1ec9nh");
        page.Find("#translate-save-Dashboard").Click();

        Overrides().Get("Dashboard", "vi").Should().Be("B\u1ea3ng tùy ch\u1ec9nh");
        page.Find("#translations-notice").TextContent.Should().Contain(Localizer(Services)["TranslationsSaved"].Value);
    }

    [Fact]
    public async Task Clearing_an_override_removes_it()
    {
        await Overrides().SetAsync("Dashboard", "vi", "B\u1ea3ng tùy ch\u1ec9nh");

        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translate-clear-Dashboard").Click();

        Overrides().Get("Dashboard", "vi").Should().BeNull();
    }

    [Fact]
    public void The_search_box_narrows_the_keys_shown()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translations-search").Input("Dashboard");

        page.FindAll("#translations-table tbody tr").Should().ContainSingle();
    }

    [Fact]
    public async Task Adding_a_language_seeds_it_from_English_and_switches_the_page_to_it()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translations-new-language").Change("fr");
        page.Find("#translations-add-language").Click();

        Overrides().Languages().Should().Contain("fr");
        Overrides().Get("Dashboard", "fr").Should().NotBeNull("an added language arrives with a full set of overrides");
        page.FindAll("#translations-language option").Select(option => option.GetAttribute("value")).Should().Contain("fr");
        page.Find("#translate-fr-Dashboard").Should().NotBeNull("the page follows the language it just added");
        await Task.CompletedTask;
    }

    [Fact]
    public void A_language_code_the_machine_does_not_know_is_refused_on_the_page()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.Find("#translations-new-language").Change("zz");
        page.Find("#translations-add-language").Click();

        page.Find("#translations-notice").TextContent.Should().Contain("zz");
        Overrides().Languages().Should().NotContain("zz");
    }

    private TranslationOverrideService Overrides() => Services.GetRequiredService<TranslationOverrideService>();
    private static IStringLocalizer<SharedStrings> Localizer(IServiceProvider services) =>
        services.GetRequiredService<IStringLocalizer<SharedStrings>>();

    [Fact]
    public void A_glossary_file_that_is_too_large_is_refused_with_a_message()
    {
        IRenderedComponent<AdminTranslations> page = RenderComponent<AdminTranslations>();

        page.FindComponent<InputFile>().UploadFiles(InputFileContent.CreateFromText(new string(' ', 300 * 1024), "glossary.json"));

        page.Find("#glossary-notice").TextContent.Should().Contain(Localizer(Services)["GlossaryUploadTooLarge"].Value);
    }
}

/// <summary>The player glossary: our own definitions of the domain vocabulary, both languages.</summary>
public sealed class GlossaryPageTests : ScreenTestContext
{
    [Fact]
    public void The_glossary_defines_the_domain_vocabulary_in_English()
    {
        IRenderedComponent<Glossary> page = RenderComponent<Glossary>();

        page.Markup.Should().Contain(Localizer(Services)["GlossaryTerm_Allowance"].Value);
        page.Markup.Should().Contain(Localizer(Services)["Glossary_Allowance"].Value);
        page.Markup.Should().Contain(Localizer(Services)["GlossaryTerm_Auction"].Value);
    }

    [Fact]
    public void The_glossary_reads_in_Vietnamese_under_a_Vietnamese_culture()
    {
        using CultureScope vietnamese = new("vi-VN");

        IRenderedComponent<Glossary> page = RenderComponent<Glossary>();

        page.Markup.Should().Contain(Localizer(Services)["Glossary"].Value);
        page.Markup.Should().Contain(Localizer(Services)["Glossary_Allowance"].Value);
        page.Markup.Should().NotContain("A permit to emit one tonne");
    }
}
