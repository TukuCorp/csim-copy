using Bunit;
using CarbonSim.Web.Components.Pages;
using CarbonSim.Web.Localization;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace CarbonSim.Web.Tests;

/// <summary>
/// Admin #39's glossary half: a JSON file of each language's terms and definitions, downloaded from
/// the console, edited, and uploaded back; the player glossary then shows it. A bad file lists every
/// problem and leaves the glossary as it was.
/// </summary>
public sealed class GlossaryServiceTests : IDisposable
{
    private readonly string _overridesFile = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-glossary-tests",
        $"overrides-{Guid.NewGuid():N}.json");

    private readonly string _glossaryFile = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-glossary-tests",
        $"glossary-{Guid.NewGuid():N}.json");

    [Fact]
    public void The_download_carries_the_shipped_terms_in_both_languages()
    {
        string json = Service().Download();

        json.Should().Contain("\"en\"");
        json.Should().Contain("\"vi\"");
        json.Should().Contain("Allowance");
    }

    [Fact]
    public void The_download_shows_the_terms_with_their_definitions()
    {
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(Service().Download());
        System.Text.Json.JsonElement allowance = document.RootElement
            .GetProperty("en")
            .EnumerateArray()
            .Single(item => item.GetProperty("term").GetString() == "Allowance");

        allowance.GetProperty("definition").GetString().Should().NotBeEmpty();
    }

    [Fact]
    public void An_uploaded_glossary_replaces_what_the_player_reads()
    {
        GlossaryService service = Service();

        service.Upload("""
            {
              "en": [ { "term": "Surrender", "definition": "Handing instruments to the regulator." } ],
              "vi": [ { "term": "Giao nộp", "definition": "Nộp hạn ngạch cho cơ quan quản lý." } ]
            }
            """);

        service.Entries("en").Should().ContainSingle().Which.Definition.Should().Be("Handing instruments to the regulator.");
        service.Entries("vi").Should().ContainSingle().Which.Term.Should().Be("Giao nộp");
        Service().Entries("en").Should().NotBeNull("an upload is a file the next read finds");
    }

    [Fact]
    public void A_bad_upload_lists_every_problem_and_keeps_the_glossary()
    {
        GlossaryService service = Service();
        service.Upload("""{ "en": [ { "term": "Cap", "definition": "The ceiling on emissions." } ] }""");

        Action upload = () => service.Upload("""
            {
              "en": [
                { "term": "", "definition": "" },
                { "term": "Cap", "definition": "One." },
                { "term": "Cap", "definition": "Two." }
              ],
              "zz": [ { "term": "One", "definition": "One." } ]
            }
            """);

        GlossaryFormatException refused = upload.Should().Throw<GlossaryFormatException>().Which;

        refused.Errors.Should().HaveCountGreaterThanOrEqualTo(3, "an empty term, a duplicate and an unknown language are each named");
        service.Entries("en").Should().ContainSingle().Which.Term.Should().Be("Cap");
    }

    [Fact]
    public void A_file_that_is_not_a_glossary_is_refused()
    {
        GlossaryService service = Service();

        Action upload = () => service.Upload("not json at all");

        upload.Should().Throw<GlossaryFormatException>();
        service.Entries("en").Should().BeNull();
    }

    [Fact]
    public void The_player_glossary_shows_the_uploaded_file()
    {
        using CultureScope culture = new("en");
        using TestContext context = new();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLocalization();

        TranslationOverrideService overrides = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { TranslationOverridesFile = _overridesFile });
        GlossaryService glossary = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { GlossaryFile = _glossaryFile },
            overrides);

        glossary.Upload("""
            {
              "en": [ { "term": "Cap", "definition": "The ceiling on a year's emissions." } ]
            }
            """);
        context.Services.AddSingleton(overrides);
        context.Services.AddSingleton(glossary);

        string markup = context.RenderComponent<Glossary>().Markup;

        markup.Should().Contain("The ceiling on a year's emissions.");
        markup.Should().Contain("Cap");
    }

    [Fact]
    public void With_no_file_the_player_glossary_reads_the_shipped_vocabulary()
    {
        using TestContext context = new();
        context.JSInterop.Mode = JSRuntimeMode.Loose;
        context.Services.AddLocalization();

        TranslationOverrideService overrides = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { TranslationOverridesFile = _overridesFile });
        context.Services.AddSingleton(overrides);
        context.Services.AddSingleton(new GlossaryService(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { GlossaryFile = _glossaryFile },
            overrides));

        string markup = context.RenderComponent<Glossary>().Markup;

        markup.Should().Contain("Allowance");
    }

    private GlossaryService Service() => new(
        new TestHostEnvironment(Path.GetTempPath()),
        new CarbonSim.Web.CarbonSimHostOptions { GlossaryFile = _glossaryFile },
        new TranslationOverrideService(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions { TranslationOverridesFile = _overridesFile }));

    public void Dispose()
    {
        foreach (string file in new[] { _overridesFile, _glossaryFile })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}
