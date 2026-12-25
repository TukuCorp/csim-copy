using CarbonSim.Web.Components.Shared;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>The run's one feed carries each of the trainer's lines in both languages.</summary>
public sealed class BilingualTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void A_line_reads_in_both_languages_whichever_one_the_trainer_uses(string culture)
    {
        using ServiceProvider services = new ServiceCollection().AddLogging().AddLocalization().BuildServiceProvider();
        IStringLocalizer<SharedStrings> strings = services.GetRequiredService<IStringLocalizer<SharedStrings>>();

        using CultureScope _ = new(culture);

        Bilingual.Both(strings, "Dashboard").Should().Be("Dashboard | B\u1ea3ng \u0111i\u1ec1u khi\u1ec3n");
    }
}
