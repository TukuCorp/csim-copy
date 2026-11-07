using Bunit;
using CarbonSim.Engine.Domain;
using CarbonSim.Engine.Scenarios;
using CarbonSim.Web.Admin;
using CarbonSim.Web.Components.Admin;
using FluentAssertions;

namespace CarbonSim.Web.Tests.Components;

/// <summary>
/// The console setup's deeper settings (Batch C1): the cap reduction entered as a target for the last
/// year (catalog `TargetEmissionsReductionsAtEndOfSimulation`) and the linear path, the finance
/// switches (`UnlimitedBudget`, `CreditLimitFactor`), automatic banking (`AutomaticAllowanceBanking`),
/// the schedule of sales by vintage (`ScheduleOfSalesByVintage`), a new sector with its own emission
/// variation (`AddNewSector`, `EmissionVariationRange`), and the four rules a scenario could set but the
/// screen could not.
/// </summary>
public sealed class SetupDepthTests : AdminScreenTestContext
{
    public SetupDepthTests()
    {
        Snapshot = AdminViewFixture.Sample(SimulationId);
        Session.Draft = new ScenarioDraft
        {
            Name = "Draft run",
            Parameters = new DraftParameters
            {
                Years = 3,
                AnnualCapReductionRate = 0.03m,
                AuctionsPerYear = 4,
                YearLengthMinutes = 20m,
                AuctionDurationMinutes = 3m,
                BausGrowthBySector = [new DraftGrowth { Sector = "Power", MinAnnualRate = 0.02m, MaxAnnualRate = 0.04m }],
            },
            Sectors = [new DraftSector { Name = "Power", EmissionShare = 1m }],
            Companies =
            [
                new DraftCompany
                {
                    Name = "Delta Power",
                    Sector = "Power",
                    Capital = 1_000_000m,
                    OverdraftLimit = 0m,
                    Units = [new DraftUnit { Name = "Delta 1", NormalOperatingProfit = 300_000m }, new DraftUnit { Name = "Delta 2", NormalOperatingProfit = 200_000m }],
                },
            ],
        };
    }

    private DraftParameters Parameters => Session.Draft!.Parameters;

    [Fact]
    public void The_currency_picker_offers_the_console_list_and_takes_the_sign_of_the_one_chosen()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.FindAll("#setup-currency-code option").Select(option => option.GetAttribute("value"))
            .Should().Contain(new[] { "USD", "VND" });

        page.Find("#setup-currency-code").Change("VND");

        Parameters.CurrencyCode.Should().Be("VND");
        Parameters.CurrencySymbol.Should().Be("\u20AB", "picking a currency takes the sign the console carries for it");
    }

    [Fact]
    public void A_reduction_target_for_the_last_year_sets_the_yearly_rate_shown_beside_it()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-reduction-target").Change("19");

        Parameters.AnnualCapReductionRate.Should().Be(0.1m, "two geometric steps of 10% leave 81%");
        page.Find("#setup-reduction").GetAttribute("value").Should().Be("10%");

        page.Find("#setup-linear-cap").Change(true);

        Parameters.LinearCapReduction.Should().BeTrue();
        Parameters.AnnualCapReductionRate.Should().Be(0.095m, "two straight steps of 9.5% of the first cap");
    }

    [Fact]
    public void The_four_scenario_rules_are_set_on_the_screen()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-penalty-multiplier").Change("3");
        page.Find("#setup-market-order-limit").Change("5");
        page.Find("#setup-free-by-year").Change("90; 85; 80");
        page.Find("#setup-emission-variation").Change("4");

        Parameters.CarbonPenaltyMultiplier.Should().Be(3m);
        Parameters.MarketOrderVariationLimit.Should().Be(0.05m);
        Parameters.FreeAllocationShareByYear.Should().Equal(0.9m, 0.85m, 0.8m);
        Parameters.EmissionVariationRange.Should().Be(0.04m);

        page.Find("#setup-free-by-year").Change(string.Empty);

        Parameters.FreeAllocationShareByYear.Should().BeNull("an empty box leaves the one share for every year");
    }

    [Fact]
    public void The_schedule_of_sales_and_the_switches_are_set_on_the_screen()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-forward-schedule").Change("20; 10");
        page.Find("#setup-automatic-banking").Change(false);
        page.Find("#setup-unlimited-budget").Change(true);

        Parameters.ForwardVintageShares.Should().Equal(0.2m, 0.1m);
        Parameters.AutomaticBanking.Should().BeFalse();
        Parameters.UnlimitedBudget.Should().BeTrue();
    }

    [Fact]
    public void A_credit_limit_factor_gives_each_company_that_multiple_of_its_operating_profit()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-credit-factor").Change("2");
        page.Find("#setup-apply-credit-factor").Click();

        Session.Draft!.Companies[0].OverdraftLimit.Should().Be(1_000_000m, "twice the 500,000 its two units earn in a year");
    }

    [Fact]
    public void A_new_sector_arrives_with_a_growth_band_and_its_own_variation_can_be_set()
    {
        IRenderedComponent<AdminSetup> page = RenderComponent<AdminSetup>();

        page.Find("#setup-new-sector-name").Change("Steel");
        page.Find("#setup-add-sector").Click();
        page.Find("#setup-sector-1-variation").Change("5");

        Session.Draft!.Sectors.Should().HaveCount(2);
        Session.Draft.Sectors[1].Name.Should().Be("Steel");
        Session.Draft.Sectors[1].EmissionShare.Should().Be(0m);
        Session.Draft.Sectors[1].EmissionVariationRange.Should().Be(0.05m);
        Parameters.BausGrowthBySector.Should().Contain(growth => growth.Sector == "Steel");
    }

    [Fact]
    public void The_draft_carries_every_new_setting_through_to_the_engine()
    {
        ScenarioDraft draft = ScenarioDraft.Parse(File.ReadAllText(Path.Combine("scenarios", "vietnam-2024.json")));
        draft.Parameters.LinearCapReduction = true;
        draft.Parameters.ForwardVintageShares = [0.2m, 0.1m];
        draft.Parameters.AutomaticBanking = false;
        draft.Parameters.UnlimitedBudget = true;
        draft.Parameters.CarbonPenaltyMultiplier = 3m;
        draft.Parameters.MarketOrderVariationLimit = 0.05m;
        draft.Parameters.EmissionVariationRange = 0.04m;
        draft.Sectors[0].EmissionVariationRange = 0.05m;

        Simulation simulation = ScenarioLoader.LoadJson(draft.ToJson(), "draft");

        simulation.Rules.LinearCapReduction.Should().BeTrue();
        simulation.Rules.ForwardVintageShares.Should().Equal(0.2m, 0.1m);
        simulation.Rules.AutomaticBanking.Should().BeFalse();
        simulation.Rules.UnlimitedBudget.Should().BeTrue();
        simulation.Rules.CarbonPenaltyMultiplier.Should().Be(3m);
        simulation.Rules.MarketOrderVariationLimit.Should().Be(0.05m);
        simulation.Rules.EmissionVariationRange.Should().Be(0.04m);
        simulation.Sectors[0].EmissionVariationRange.Should().Be(0.05m);
    }
}
