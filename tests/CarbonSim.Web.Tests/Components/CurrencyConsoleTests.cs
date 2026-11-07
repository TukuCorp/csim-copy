using Bunit;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using CarbonSim.Web.Resources;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// Admin #38 on the console: the list of currencies an exercise can be set to, with its sign and
/// decimals, an add form, and a removal that a run in that currency stops.
/// </summary>
public sealed class CurrencyConsoleTests : AdminScreenTestContext
{
    public CurrencyConsoleTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
    }

    [Fact]
    public void The_page_lists_every_currency_and_marks_the_one_a_run_uses()
    {
        IRenderedComponent<AdminCurrencies> page = Page();

        page.Find("#currency-table").Should().NotBeNull();
        page.Markup.Should().Contain("USD");
        page.Markup.Should().Contain("VND");
        page.Find("#currency-in-use-USD").TextContent.Should().Contain(Localizer()["CurrencyInUse"].Value);
        page.FindAll("#currency-in-use-VND").Should().BeEmpty();
    }

    [Fact]
    public void Adding_a_currency_puts_it_on_the_list()
    {
        IRenderedComponent<AdminCurrencies> page = Page();

        page.Find("#currency-new-code").Change("EUR");
        page.Find("#currency-new-symbol").Change("\u20AC");
        page.Find("#currency-new-decimals").Change("2");
        page.Find("#currency-add").Click();

        Session.Actions.Should().Contain("add-currency:EUR:\u20AC:2");
        page.Markup.Should().Contain("EUR");
    }

    [Fact]
    public void Saving_a_currency_sends_its_new_sign_and_decimals()
    {
        IRenderedComponent<AdminCurrencies> page = Page();

        page.Find("#currency-symbol-VND").Change("d");
        page.Find("#currency-decimals-VND").Change("1");
        page.Find("#currency-save-VND").Click();

        Session.Actions.Should().Contain("update-currency:VND:d:1");
    }

    [Fact]
    public void Removing_a_currency_a_run_uses_is_refused_with_the_reason_on_the_page()
    {
        IRenderedComponent<AdminCurrencies> page = Page();

        page.Find("#currency-remove-USD").Click();

        page.Find("#currency-notice").TextContent.Should().Contain(Localizer()["CurrencyNotRemovable"].Value);
    }

    [Fact]
    public void A_player_is_turned_away()
    {
        Snapshot = AdminSnapshot.Denied("mere-player@example.com");

        IRenderedComponent<AdminCurrencies> page = Page();

        page.Markup.Should().Contain(Localizer()["AdminAccessDenied"].Value);
        page.FindAll("#currency-table").Should().BeEmpty();
    }

    private IRenderedComponent<AdminCurrencies> Page() =>
        RenderComponent<AdminCurrencies>(parameters => parameters.AddCascadingValue(Snapshot));

    private IStringLocalizer<SharedStrings> Localizer() =>
        Services.GetRequiredService<IStringLocalizer<SharedStrings>>();
}
