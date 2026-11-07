using System.Xml.Linq;
using FluentAssertions;

namespace CarbonSim.Web.Tests;

/// <summary>
/// A key with a missing or English-identical Vietnamese value quietly shows English to a
/// Vietnamese reader, which is exactly the failure the language switch is meant to prevent. The
/// allow-list holds the entries that honestly read the same in both languages: the product name,
/// the loanword, the bot code, the language names in their own language, the tonne unit, and
/// the OTC market code.
/// </summary>
public sealed class VietnameseCompletenessTests
{
    private static readonly HashSet<string> IdenticalAllowed = new(StringComparer.Ordinal)
    {
        "AppTitle",
        "Email",
        "OwnerAi",
        "English",
        "Vietnamese",
        "TonnesShort",
        "GlossaryTerm_Otc",
    };

    [Fact]
    public void Every_English_key_has_a_Vietnamese_value_that_does_not_fall_back_to_English()
    {
        Dictionary<string, string> english = Read("SharedStrings.resx");
        Dictionary<string, string> vietnamese = Read("SharedStrings.vi.resx");

        english.Should().NotBeEmpty();
        vietnamese.Keys.Should().BeEquivalentTo(english.Keys, "a key with no Vietnamese value would fall back to English");

        List<string> identical = [];

        foreach ((string key, string value) in english)
        {
            value.Should().NotBeNullOrWhiteSpace($"the English value of {key} is part of the shipped screens");
            vietnamese[key].Should().NotBeNullOrWhiteSpace($"the Vietnamese value of {key} is what a Vietnamese reader sees");

            if (string.Equals(vietnamese[key], value, StringComparison.Ordinal) && !IdenticalAllowed.Contains(key))
            {
                identical.Add(key);
            }
        }

        identical.Should().BeEmpty("a Vietnamese value identical to the English one is a translation still to write");
    }

    private static Dictionary<string, string> Read(string fileName)
    {
        string path = Path.Combine(RepositoryRoot(), "src", "CarbonSim.Web", "Resources", fileName);

        File.Exists(path).Should().BeTrue($"{fileName} is part of the shipped screens");

        XDocument document = XDocument.Load(path);

        return document.Root!
            .Elements("data")
            .ToDictionary(
                element => element.Attribute("name")!.Value,
                element => element.Element("value")?.Value ?? string.Empty);
    }

    /// <summary>Walks up from the test's own output folder to the folder holding the solution.</summary>
    private static string RepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CarbonSim.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("The repository root could not be found from the test output folder.");
    }
}
