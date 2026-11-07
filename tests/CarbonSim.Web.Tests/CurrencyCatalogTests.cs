using CarbonSim.Web.Currency;
using FluentAssertions;

namespace CarbonSim.Web.Tests;

/// <summary>
/// Admin #38: the currencies an exercise can be set to, kept in a JSON file in the app data folder.
/// Dollars and dong are what a host that has configured nothing offers, so no existing exercise
/// changes; the rest is a trainer's list to add to, change and remove from.
/// </summary>
public sealed class CurrencyCatalogTests : IDisposable
{
    private readonly string _file = Path.Combine(
        Path.GetTempPath(),
        "carbonsim-currency-tests",
        $"currencies-{Guid.NewGuid():N}.json");

    [Fact]
    public void The_list_opens_on_dollars_and_dong()
    {
        ExerciseCurrencyCatalog catalog = Catalog();

        catalog.Entries().Select(entry => entry.Code).Should().Equal("USD", "VND");
        catalog.Find("usd")!.Symbol.Should().Be("$");
        catalog.Find("VND")!.Decimals.Should().Be(0);
    }

    [Fact]
    public async Task A_currency_added_is_on_the_list_when_the_file_is_read_again()
    {
        await Catalog().AddAsync("EUR", "\u20AC", 2);

        ExerciseCurrencyCatalog reread = Catalog();

        reread.Find("EUR").Should().Be(new ExerciseCurrency("EUR", "\u20AC", 2));
        reread.Entries().Should().HaveCount(3, "the two shipped currencies are seeded into the file the first time it is written");
    }

    [Fact]
    public async Task An_edit_changes_the_sign_and_the_decimals()
    {
        await Catalog().UpdateAsync("VND", "d", 1);

        Catalog().Find("VND").Should().Be(new ExerciseCurrency("VND", "d", 1));
    }

    [Fact]
    public async Task A_currency_a_run_plays_in_cannot_be_removed()
    {
        ExerciseCurrencyCatalog catalog = Catalog();

        Func<Task> remove = () => catalog.RemoveAsync("USD", ["usd"]);

        await remove.Should().ThrowAsync<InvalidOperationException>().WithMessage("*in use*");
        catalog.Find("USD").Should().NotBeNull("a refused removal leaves the list as it was");
    }

    [Fact]
    public async Task A_currency_nothing_uses_comes_off_the_list()
    {
        ExerciseCurrencyCatalog catalog = Catalog();
        await catalog.AddAsync("EUR", "\u20AC", 2);

        await catalog.RemoveAsync("EUR", ["USD"]);

        Catalog().Find("EUR").Should().BeNull();
    }

    [Fact]
    public async Task A_code_that_is_not_letters_and_decimals_outside_their_range_are_refused()
    {
        ExerciseCurrencyCatalog catalog = Catalog();

        Func<Task> lettersOnly = () => catalog.AddAsync("US1", "$", 2);
        Func<Task> decimals = () => catalog.AddAsync("CHF", "CHF", 9);
        Func<Task> twice = async () =>
        {
            await catalog.AddAsync("EUR", "\u20AC", 2);
            await catalog.AddAsync("EUR", "\u20AC", 2);
        };

        await lettersOnly.Should().ThrowAsync<ArgumentException>();
        await decimals.Should().ThrowAsync<ArgumentOutOfRangeException>();
        await twice.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public void The_default_file_lives_in_the_app_data_folder()
    {
        ExerciseCurrencyCatalog catalog = new(
            new TestHostEnvironment(Path.GetTempPath()),
            new CarbonSim.Web.CarbonSimHostOptions());

        catalog.FilePath.Should().Be(Path.Combine(Path.GetTempPath(), "App_Data", "currencies.json"));
    }

    private ExerciseCurrencyCatalog Catalog() =>
        new(new TestHostEnvironment(Path.GetTempPath()), new CarbonSim.Web.CarbonSimHostOptions { CurrenciesFile = _file });

    public void Dispose()
    {
        if (File.Exists(_file))
        {
            File.Delete(_file);
        }
    }
}
